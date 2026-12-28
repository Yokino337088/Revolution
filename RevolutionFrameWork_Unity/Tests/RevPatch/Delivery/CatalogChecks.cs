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

    /// <summary>替换一个核心图集，再给大厅增加传递依赖，同时验证原版仍可独立使用。</summary>
    internal static void Run()
    {
        foreach (var platform in new[] { "PC", "Android" })
        {
            var files = new[] { FileEntry("atlas", 'a', false), FileEntry("lobby", 'b', false, "atlas"), FileEntry("stage", 'c', true, "atlas") };
            const string original = "UI/Home|lobby|Home\nScene/Stage|stage|Stage\n";
            var baseline = RevBundleCatalog.Create(platform, Pack(original), files);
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
