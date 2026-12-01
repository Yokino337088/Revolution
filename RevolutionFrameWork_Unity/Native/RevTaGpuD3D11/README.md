# 构建 Windows 编辑器 GPU 计时插件

`RevTaGpuD3D11.cpp` 通过 Unity 的原生渲染事件，在同一 D3D11 上下文围住指定离屏绘制。Unity 工程在 `Assets/Revolution/Editor/RevTechnicalArt/Plugins` 分发编辑器 DLL。

在已装 Windows SDK 的 **x64 Native Tools Command Prompt for Visual Studio** 中，从本文件目录运行。输出完成后重启已加载过插件的 Unity。

```bat
set "OUT=%TEMP%\RevTaGpuD3D11"
mkdir "%OUT%"
cl.exe /nologo /utf-8 /std:c++17 /EHsc /W4 /O2 /MT /LD /Fo:"%OUT%\RevTaGpuD3D11.obj" RevTaGpuD3D11.cpp /link /OUT:"%OUT%\RevolutionTaGpuD3D11.dll" /IMPLIB:"%OUT%\RevolutionTaGpuD3D11.lib" /Brepro
copy /Y "%OUT%\RevolutionTaGpuD3D11.dll" "..\..\Assets\Revolution\Editor\RevTechnicalArt\Plugins\RevolutionTaGpuD3D11.dll"
```

使用 `dumpbin /exports` 核对 `RevTaGpuRenderEvent`、`RevTaGpuCreate`、`RevTaGpuRead` 和 `RevTaGpuClose`，再通过 `ta.profile` 检查有效样本。保持 Unity 的插件元数据为 Windows x64 Editor 专用。

[Unity 原生渲染插件](https://docs.unity3d.com/2022.3/Documentation/Manual/NativePluginInterface.html) · [D3D11 时间戳有效性](https://learn.microsoft.com/en-us/windows/win32/api/d3d11/ns-d3d11-d3d11_query_data_timestamp_disjoint)
