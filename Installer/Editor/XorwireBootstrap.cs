using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

// Imports the bundled XORWIRE.unitypackage into Assets/Main/XORWIRE (the paths stored in the
// .unitypackage), and offers to re-import when the bundled version differs from the installed one.
[InitializeOnLoad]
static class XorwireBootstrap
{
    const string InstalledPackageJson = "Assets/Main/XORWIRE/package.json";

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
                $"Update XORWIRE {installed} -> {bundled}?\nFiles in Assets/Main/XORWIRE will be overwritten.",
                "Update", "Not now"))
            return;

        Debug.Log($"[XORWIRE] Importing XORWIRE {bundled} into Assets/Main/XORWIRE");
        AssetDatabase.ImportPackage(unityPackage, false);
    }
}
