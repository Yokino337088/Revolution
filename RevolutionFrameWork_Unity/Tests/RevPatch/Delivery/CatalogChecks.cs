using System;
using System.IO;
using Revolution;

/// <summary>让 Windows 与 Linux CI 检查同版核心替换、映射扩展和错误依赖；不联网或启动游戏。</summary>
internal static class CatalogChecks
{
    /// <summary>创建一条已排序文件记录，空组属于必须离线可读的核心。</summary>
    private static RevBundleFile FileEntry(string name, char hash, bool optional, params string[] dependencies)
    {
        return new RevBundleFile
        {
            name = name,
            size = 12,
            sha256 = new string(hash, 64),
            groups = optional ? new[] { "Chapter02" } : Array.Empty<string>(),
            dependencies = dependencies
        };
    }

    /// <summary>将逻辑地址按玩家实际使用的压缩格式交给生产解析器。</summary>
    private static string Pack(string lines)
    {
        return Convert.ToBase64String(RevResMapCodec.Pack(lines));
    }

    /// <summary>只接受目录判错，通信或其它无关异常不能算通过。</summary>
    private static void Refused(Action action)
    {
        try
        {
            action();
        }
        catch (InvalidDataException)
        {
            return;
        }
        throw new InvalidOperationException("不兼容的 V2 目录被接受");
    }

    /// <summary>用与客户端相同的空间计算校验无缺口、并行临时段、容量边界和整数溢出。</summary>
    private static void Storage()
    {
        // 文件合计 26 字节。三个并行请求最坏再占 11 + 7 + 5 字节，另含目录和四份验证记录的预留。
        var sizes = new long[] { 7, 11, 3, 5 };
        const long budget = 65536L + 4 * 8192L + 26 + 23;
        if (RevBundleStorage.RequiredSpaceBytes(Array.Empty<long>()) != 0 ||
            RevBundleStorage.RequiredSpaceBytes(sizes) != budget ||
            RevBundleStorage.RequiredSpaceBytes(new long[] { 3, 5, 7, 11 }) != budget ||
            RevBundleStorage.RequiredSpaceBytes(new long[] { 100 }) != 65536L + 8192L + 200)
        {
            throw new InvalidOperationException("资源更新没有按缺失量和实际并行数预留空间");
        }
        RevBundleStorage.VerifyFreeSpace(0, Array.Empty<long>());
        RevBundleStorage.VerifyFreeSpace(budget, sizes);
        Refused(() => RevBundleStorage.VerifyFreeSpace(budget - 1, sizes));
        Refused(() => RevBundleStorage.VerifyFreeSpace(-1, sizes));
        Refused(() => RevBundleStorage.RequiredSpaceBytes(new long[] { 0 }));
        Refused(() => RevBundleStorage.RequiredSpaceBytes(new long[] { -1 }));
        Refused(() => RevBundleStorage.RequiredSpaceBytes(new long[] { long.MaxValue }));
    }

    /// <summary>同一逻辑地址可迁到新物理包，但不能丢失可用组。菱形图先取公共叶子且不得重复。</summary>
    private static void Relocation(string platform, RevBundleCatalog baseline)
    {
        var files = new[]
        {
            FileEntry("atlas", 'a', false), FileEntry("home", 'b', false, "left", "right"),
            FileEntry("left", 'd', false, "atlas"), FileEntry("right", 'e', false, "atlas"),
            FileEntry("stage", 'c', true, "home")
        };
        string packed = Pack("UI/Home|home|Home\nScene/Stage|stage|Stage\n");
        var candidate = RevBundleCatalog.Create(platform, packed, files, baseline);
        var dependencies = candidate.Dependencies("home");
        if (string.Join(",", dependencies) != "atlas,left,right" ||
            !candidate.Map.TryGetLocation("UI/Home", out var name, out _) || name != "home")
        {
            throw new InvalidOperationException("新目录未保留旧逻辑地址或公共依赖没有去重");
        }
        dependencies[0] = "outside";
        if (candidate.Dependencies("home")[0] != "atlas")
        {
            throw new InvalidOperationException("调用者修改诊断副本污染了活动依赖");
        }
        // 每次重新创建被修改的记录，不触碰上面已经成功发布的候选对象。
        var invalid = (RevBundleFile[])files.Clone();
        invalid[4] = FileEntry("stage", 'c', true, "home");
        invalid[4].groups = new[] { "Unknown" };
        Refused(() => RevBundleCatalog.Create(platform, packed, invalid, baseline));
        invalid[4] = FileEntry("stage", 'c', true, "home");
        invalid[4].dependencies = null;
        Refused(() => RevBundleCatalog.Create(platform, packed, invalid, baseline));
        invalid[4] = FileEntry("../stage", 'c', true, "home");
        Refused(() => RevBundleCatalog.Create(platform, packed, invalid, baseline));
        Refused(() => RevBundleCatalog.Create(platform, "not-a-map", files, baseline));
    }

    /// <summary>替换一个核心图集，再给大厅增加传递依赖，同时验证原版仍可独立使用。</summary>
    internal static void Run()
    {
        Storage();
        foreach (var platform in new[] { "PC", "Android" })
        {
            var files = new[] { FileEntry("atlas", 'a', false), FileEntry("lobby", 'b', false, "atlas"), FileEntry("stage", 'c', true, "atlas") };
            const string original = "UI/Home|lobby|Home\nScene/Stage|stage|Stage\n";
            var baseline = RevBundleCatalog.Create(platform, Pack(original), files);
            Relocation(platform, baseline);
            var changed = new[] { FileEntry("atlas", 'd', false, "shared"), FileEntry("lobby", 'b', false, "atlas"),
                FileEntry("shared", 'e', false), FileEntry("stage", 'c', true, "atlas") };
            var next = RevBundleCatalog.Create(platform, Pack(original + "UI/Extra|shared|Extra\n"), changed, baseline);
            if (next.Dependencies("lobby").Length != 2 || baseline.Dependencies("lobby").Length != 1 ||
                !next.Map.TryGetLocation("UI/Extra", out string bundle, out _) || bundle != "shared")
            {
                throw new InvalidOperationException("传递依赖或地址没有随目录一起更新");
            }
            Refused(() => RevBundleCatalog.Create(platform, Pack("UI/Home|lobby|Home\n"), changed, baseline));
            Refused(() => RevBundleCatalog.Create(platform, Pack(original.Replace("|lobby|", "|stage|")), changed, baseline));
            Refused(() => RevBundleCatalog.Create(platform, Pack(original.Replace("|lobby|", "|absent|")), changed, baseline));
            Refused(() => RevBundleCatalog.Create(platform, Pack(original), new[] { files[0], FileEntry("lobby", 'b', false, "stage"), files[2] }, baseline));
            Refused(() => RevBundleCatalog.Create(platform, Pack(original), new[] { FileEntry("atlas", 'a', false, "lobby"), files[1], files[2] }, baseline));
            Refused(() => RevBundleCatalog.Create(platform, Pack(original), new[] { files[0], FileEntry("lobby", 'b', false, "absent"), files[2] }, baseline));
            Refused(() => RevBundleCatalog.Create(platform, Pack(original), new[] { files[0], files[0], files[2] }, baseline));
        }
    }
}
