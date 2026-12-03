using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

// Imports the bundled XORWIRE.unitypackage into Assets/Main/XORWIRE (the paths stored in the
// .unitypackage), and offers to re-import when the bundled version differs from the installed one.
// Prefabs, assets and materials that already exist in the project are left alone, so project edits survive updates.
[InitializeOnLoad]
static class XorwireBootstrap
{
    const string InstalledPackageJson = "Assets/Main/XORWIRE/package.json";
    static readonly string[] KeepIfExists = { ".prefab", ".asset", ".mat" };

    [Serializable] class Manifest { public string version; }

    static XorwireBootstrap() => EditorApplication.delayCall += Run;

    static void Run()
    {
        if (SessionState.GetBool("XORWIRE_BootstrapChecked", false)) return;
        SessionState.SetBool("XORWIRE_BootstrapChecked", true);

        PackageInfo info = PackageInfo.FindForAssembly(typeof(XorwireBootstrap).Assembly);
        if (info == null) return; // not running from an installed package

        string unityPackage = Path.Combine(info.resolvedPath, "XORWIRE.unitypackage");
        string versionFile = Path.Combine(info.resolvedPath, "XORWIRE.version");
        if (!File.Exists(unityPackage) || !File.Exists(versionFile))
        {
            Debug.LogError("[XORWIRE] Installer package is missing XORWIRE.unitypackage or XORWIRE.version.");
            return;
        }

        string bundled = File.ReadAllText(versionFile).Trim();
        string installed = File.Exists(InstalledPackageJson)
            ? JsonUtility.FromJson<Manifest>(File.ReadAllText(InstalledPackageJson)).version
            : null;

        if (installed == bundled) return;

        if (installed != null && !EditorUtility.DisplayDialog("XORWIRE",
                $"Update XORWIRE {installed} -> {bundled}?\nScripts are overwritten; existing prefabs, assets and materials are kept.",
                "Update", "Not now"))
            return;

        string filtered = WithoutExisting(unityPackage, out List<string> kept);
        foreach (string path in kept) Debug.Log($"[XORWIRE] Kept existing {path}");

        Debug.Log($"[XORWIRE] Importing XORWIRE {bundled} into Assets/Main/XORWIRE");
        AssetDatabase.ImportPackage(filtered, false);
    }

    // Copies the .unitypackage (a gzipped tar with one "<guid>/" folder per asset), dropping every
    // asset whose path is a KeepIfExists type that already exists in the project.
    static string WithoutExisting(string source, out List<string> kept)
    {
        var entries = new List<(string name, byte[] header, byte[] data)>();
        using (var gz = new GZipStream(File.OpenRead(source), CompressionMode.Decompress))
        {
            var header = new byte[512];
            while (ReadFully(gz, header) && header[0] != 0)
            {
                string name = Encoding.ASCII.GetString(header, 0, 100).TrimEnd('\0');
                if (name.StartsWith("./")) name = name.Substring(2);
                long size = Convert.ToInt64(Encoding.ASCII.GetString(header, 124, 12).Trim('\0', ' '), 8);
                var data = new byte[size];
                ReadFully(gz, data);
                ReadFully(gz, new byte[Pad(size)]);
                entries.Add((name, (byte[])header.Clone(), data));
            }
        }

        kept = new List<string>();
        var skip = new HashSet<string>();
        foreach (var e in entries.Where(e => e.name.EndsWith("/pathname")))
        {
            string path = Encoding.UTF8.GetString(e.data).Split('\n')[0].Trim();
            if (KeepIfExists.Contains(Path.GetExtension(path).ToLowerInvariant()) && File.Exists(path))
            {
                skip.Add(e.name.Split('/')[0]);
                kept.Add(path);
            }
        }

        string output = Path.GetFullPath("Temp/XORWIRE.filtered.unitypackage");
        using (var gz = new GZipStream(File.Create(output), CompressionMode.Compress))
        {
            foreach (var e in entries)
            {
                if (skip.Contains(e.name.Split('/')[0])) continue;
                gz.Write(e.header, 0, e.header.Length);
                gz.Write(e.data, 0, e.data.Length);
                gz.Write(new byte[Pad(e.data.Length)], 0, Pad(e.data.Length));
            }
            gz.Write(new byte[1024], 0, 1024); // end-of-archive marker
        }
        return output;
    }

    static int Pad(long size) => (int)((512 - size % 512) % 512);

    static bool ReadFully(Stream s, byte[] buffer)
    {
        int read = 0;
        while (read < buffer.Length)
        {
            int n = s.Read(buffer, read, buffer.Length - read);
            if (n == 0) return false;
            read += n;
        }
        return true;
    }
}
