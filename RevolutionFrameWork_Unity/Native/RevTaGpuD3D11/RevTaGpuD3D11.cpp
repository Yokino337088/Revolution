// RevTaGpuD3D11.cpp —— 在 Unity 实际使用的 D3D11 上下文测量两条 GPU 时间戳之间的绘制。
// Windows x64 编辑器通过 IssuePluginEvent 调用。所有上下文操作留在渲染线程。
#include <d3d11.h>
#include <wrl/client.h>
#include <cstdint>
#include <memory>
#include <mutex>
#include <unordered_map>

using Microsoft::WRL::ComPtr;

namespace
{
    // 三段命令以整数传给 Unity。第四个值保留，回调不接触托管对象。
    enum EventPhase { Begin = 0, End = 1, Poll = 2 };
    // 一个工单对应一次 GPU 测量。链接由当前活动查询持有，直到收齐结果或已关闭。
    struct Probe
    {
        ComPtr<ID3D11Device> device;                  // 同一 Unity 渲染设备，持有到查询退场。
        ComPtr<ID3D11Query> disjoint, start, finish;  // 频率有效性、起点和终点各一条查询。
        bool opened = false;                        // 是否已经 Begin 但尚需 End disjoint。
        bool abandoned = false;                     // 取消后只归还已开始的查询，不再读 GPU。
        int status = 0;                             // 0 等待，1 有效，-1 设备或查询错误，-2 时间戳失效。
        double ms = 0;                              // 有效标记区间，单位毫秒。
    };

    // 渲染线程推进状态与编辑线程取终态共用互斥；没有等待显卡完成的循环。
    std::mutex gate;
    std::unordered_map<int, std::unique_ptr<Probe>> probes;
    unsigned int nextId = 0;

    // 在真正绘制前开启时间戳查询。清屏等准备已在回调前排队。
    void BeginProbe(Probe& probe, ID3D11DeviceContext& context)
    {
        D3D11_QUERY_DESC descriptor{ D3D11_QUERY_TIMESTAMP_DISJOINT, 0 };
        HRESULT result = probe.device->CreateQuery(&descriptor, probe.disjoint.GetAddressOf());
        descriptor.Query = D3D11_QUERY_TIMESTAMP;
        if (FAILED(result) || FAILED(probe.device->CreateQuery(&descriptor, probe.start.GetAddressOf())) ||
            FAILED(probe.device->CreateQuery(&descriptor, probe.finish.GetAddressOf())))
        {
            probe.status = -1;
            return;
        }
        context.Begin(probe.disjoint.Get());
        context.End(probe.start.Get());
        probe.opened = true;
    }

    // 查询只在渲染线程非阻塞读取。GPU 频率波动导致不连续时，整条样本作废。
    void PollProbe(Probe& probe, ID3D11DeviceContext& context)
    {
        if (!probe.disjoint || probe.opened)
        {
            return;
        }
        constexpr UINT Flags = D3D11_ASYNC_GETDATA_DONOTFLUSH;
        D3D11_QUERY_DATA_TIMESTAMP_DISJOINT span{};
        UINT64 start = 0;
        UINT64 finish = 0;
        HRESULT a = context.GetData(probe.disjoint.Get(), &span, sizeof span, Flags);
        HRESULT b = context.GetData(probe.start.Get(), &start, sizeof start, Flags);
        HRESULT c = context.GetData(probe.finish.Get(), &finish, sizeof finish, Flags);
        if (FAILED(a) || FAILED(b) || FAILED(c))
        {
            probe.status = -1;
        }
        else if (a == S_OK && b == S_OK && c == S_OK)
        {
            if (span.Disjoint || span.Frequency == 0 || finish <= start)
            {
                probe.status = -2;
                return;
            }
            probe.ms = 1000.0 * static_cast<double>(finish - start) / static_cast<double>(span.Frequency);
            probe.status = 1;
        }
    }

    // Unity 在实际渲染队列中的指定位置调用。取消后若已经 Begin，也执行对应的 End。
    void __stdcall OnRenderEvent(int eventId) noexcept
    {
        std::lock_guard<std::mutex> lock(gate);
        auto found = probes.find(eventId / 4);
        if (found == probes.end() || found->second->status != 0)
        {
            return;
        }
        Probe& probe = *found->second;
        ComPtr<ID3D11DeviceContext> context;
        probe.device->GetImmediateContext(context.GetAddressOf());
        if (!context)
        {
            probe.status = -1;
            return;
        }
        switch (eventId % 4)
        {
        case Begin:
            BeginProbe(probe, *context.Get());
            break;
        case End:
            if (probe.opened)
            {
                context->End(probe.finish.Get());
                context->End(probe.disjoint.Get());
                probe.opened = false;
                if (probe.abandoned)
                {
                    probes.erase(found);
                    break;
                }
                // 图形调用可在 Game 视图关闭时运行。显式发出批次，Flush 在结束时间戳之外。
                context->Flush();
            }
            break;
        case Poll:
            PollProbe(probe, *context.Get());
            break;
        }
    }
}

using RenderEvent = void (__stdcall*)(int);

// 返回供 Unity CommandBuffer 与 GL.IssuePluginEvent 调用的稳定原生回调。
extern "C" __declspec(dllexport) RenderEvent RevTaGpuRenderEvent() noexcept
{
    return &OnRenderEvent;
}

// 从 Unity 的实际 D3D11 纹理取得设备。不创建另一块显卡设备，也不在此线程访问上下文。
extern "C" __declspec(dllexport) int RevTaGpuCreate(ID3D11Resource* texture) noexcept
{
    if (!texture)
    {
        return 0;
    }
    try
    {
        auto probe = std::make_unique<Probe>();
        texture->GetDevice(probe->device.GetAddressOf());
        if (!probe->device)
        {
            return 0;
        }
        std::lock_guard<std::mutex> lock(gate);
        // Unity 的 eventId 是带符号整数。编号即使循环也不复用当前占用项。
        nextId = nextId % 0x1ffffffe + 1;
        int id = static_cast<int>(nextId);
        return probes.emplace(id, std::move(probe)).second ? id : 0;
    }
    catch (...)
    {
        return 0;
    }
}

// 取回已经由渲染线程填好的结果。该调用不访问图形上下文。
extern "C" __declspec(dllexport) int RevTaGpuRead(int id, double* ms) noexcept
{
    std::lock_guard<std::mutex> lock(gate);
    auto found = probes.find(id);
    if (found == probes.end() || !ms)
    {
        return -1;
    }
    *ms = found->second->ms;
    return found->second->status;
}

// 取消未开启的查询，或等已排队的 End 完成后释放；旧回调之间只传安全整数。
extern "C" __declspec(dllexport) void RevTaGpuClose(int id) noexcept
{
    std::lock_guard<std::mutex> lock(gate);
    auto found = probes.find(id);
    if (found != probes.end())
    {
        if (found->second->opened)
        {
            found->second->abandoned = true;
        }
        else
        {
            probes.erase(found);
        }
    }
}
