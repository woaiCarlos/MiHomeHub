// Copyright (C) 2026 Feiyu
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace MiHomeHub.Services.MacOS;

/// <summary>
/// macOS 开机启动 = 当前用户的 LaunchAgent（~/Library/LaunchAgents/com.mihomehub.app.plist）。
/// 对应 Windows 侧的 HKCU Run 键：都只对当前用户生效，不需要管理员权限。
/// <para>
/// 装在 LaunchAgents 而不是 LaunchDaemons：这是 GUI 程序，要能随用户登录在交互会话里跑。
/// ProgramType 用 Interactive 是为了让系统别把它当后台任务限流。
/// </para>
/// </summary>
internal static class MacOsLaunchAgent
{
    /// <summary>LaunchAgent 的 Label，同时用作 plist 文件名。</summary>
    private const string Label = "com.mihomehub.app";

    private const string FileName = "com.mihomehub.app.plist";

    /// <summary>启动项当前是否指向传入的可执行文件路径。</summary>
    public static bool IsEnabled(string executablePath)
    {
        if (!OperatingSystem.IsMacOS()) return false;
        if (string.IsNullOrEmpty(executablePath)) return false;
        try
        {
            var path = PlistPath();
            if (!File.Exists(path)) return false;
            var target = ReadProgramArgument(path);
            return target is not null && string.Equals(target, executablePath, StringComparison.Ordinal);
        }
        catch
        {
            // plist 损坏或读不了：按「没启用」处理，启动项在下次 Apply 时会被重写
            return false;
        }
    }

    /// <summary>写入 / 删除启动项，返回是否成功。</summary>
    public static bool Apply(string executablePath, bool enabled)
    {
        if (!OperatingSystem.IsMacOS()) return false;
        if (!enabled) return Delete();
        if (string.IsNullOrEmpty(executablePath)) return false;
        try
        {
            var path = PlistPath();
            // 拿不到用户目录时会拼出相对路径，那会把 plist 写到当前工作目录，必须挡住
            if (!Path.IsPathRooted(path)) return false;
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var xml = BuildPlist(executablePath);
            // 先写临时文件再替换：写到一半断电也不会留下半截 plist
            //（launchd 读到坏 plist 会直接忽略它，开机启动就静默失效了）
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, xml);
            File.Move(tmp, path, overwrite: true);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 启动时对齐一次：升级或换安装目录后旧的可执行文件路径会失效，
    /// 这里让 plist 重新指向当前路径；关掉了开机启动就把残留的 plist 清掉。
    /// </summary>
    public static void Sync(string executablePath, bool enabled)
    {
        if (!OperatingSystem.IsMacOS()) return;
        if (string.IsNullOrEmpty(executablePath)) return;
        if (!enabled)
        {
            Delete();
            return;
        }
        if (IsEnabled(executablePath)) return;
        Apply(executablePath, true);
    }

    private static bool Delete()
    {
        try
        {
            var path = PlistPath();
            if (!File.Exists(path)) return true; // 本来就没有也算成功
            File.Delete(path);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string PlistPath() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        "Library", "LaunchAgents", FileName);

    /// <summary>生成 LaunchAgent 的 plist 内容。</summary>
    private static string BuildPlist(string executablePath)
    {
        var doc = new XDocument(
            new XDeclaration("1.0", "UTF-8", null),
            new XDocumentType("plist", "-//Apple//DTD PLIST 1.0//EN",
                "http://www.apple.com/DTDs/PropertyList-1.0.dtd", null),
            new XElement("plist",
                new XAttribute("version", "1.0"),
                new XElement("dict",
                    new XElement("key", "Label"), new XElement("string", Label),
                    new XElement("key", "ProgramArguments"),
                    new XElement("array", new XElement("string", executablePath)),
                    // 登录时启动一次
                    new XElement("key", "RunAtLoad"), new XElement("true"),
                    // 进程自己退出了不要拉起来：GUI 程序崩了就等用户下次开
                    new XElement("key", "KeepAlive"), new XElement("false"),
                    new XElement("key", "ProcessType"), new XElement("string", "Interactive"))));

        using var writer = new StringWriter();
        doc.Save(writer);
        return writer.ToString();
    }

    /// <summary>从 plist 里读回 ProgramArguments[0]（读不到返回 null）。</summary>
    private static string? ReadProgramArgument(string path)
    {
        var settings = new XmlReaderSettings
        {
            // Apple 的 plist 带 DOCTYPE 声明：必须显式允许忽略 DTD，否则读回来直接抛异常
            DtdProcessing = DtdProcessing.Ignore,
            XmlResolver = null
        };
        using var reader = XmlReader.Create(path, settings);
        var doc = XDocument.Load(reader);
        var dict = doc.Root?.Element("dict");
        if (dict is null) return null;

        // plist 的 dict 是 key / value 严格交替的，按两个一组读
        var children = dict.Elements().ToList();
        for (var i = 0; i + 1 < children.Count; i += 2)
        {
            if (children[i].Name.LocalName != "key" || children[i].Value != "ProgramArguments") continue;
            var array = children[i + 1];
            if (array.Name.LocalName != "array") return null;
            return array.Elements()
                .FirstOrDefault(e => e.Name.LocalName == "string")?.Value;
        }
        return null;
    }
}
