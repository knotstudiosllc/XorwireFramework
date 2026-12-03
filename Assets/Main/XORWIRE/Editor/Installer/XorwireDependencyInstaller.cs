using System.Linq;

using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;

using UnityEngine;

[InitializeOnLoad]
static class XorwireDependencyInstaller
{
    static readonly (string name, string id)[] Deps =
    {
        ("com.unity.nuget.newtonsoft-json", "com.unity.nuget.newtonsoft-json"),
        ("com.unity.render-pipelines.universal", "com.unity.render-pipelines.universal"),
        ("com.unity.ugui", "com.unity.ugui"),
        ("com.unity.addressables", "com.unity.addressables"),
        ("com.unity.modules.xr", "com.unity.modules.xr"),
        ("com.meta.xr.sdk.platform", "com.meta.xr.sdk.platform"),
        ("com.cysharp.unitask", "https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask"),
        ("com.bitheads.braincloud", "https://github.com/getbraincloud/braincloud-unity-package.git"),
    };

    static ListRequest _list;

    static XorwireDependencyInstaller()
    {
        if (SessionState.GetBool("XORWIRE_DepsChecked", false)) return;
        SessionState.SetBool("XORWIRE_DepsChecked", true);
        _list = Client.List(offlineMode: true, includeIndirectDependencies: true);
        EditorApplication.update += Poll;
    }

    static void Poll()
    {
        if (!_list.IsCompleted) return;
        EditorApplication.update -= Poll;
        if (_list.Status != StatusCode.Success) { Debug.LogError($"[XORWIRE] Package list failed: {_list.Error?.message}"); return; }

        var installed = _list.Result.Select(p => p.name).ToHashSet();
        var missing = Deps.Where(d => !installed.Contains(d.name)).Select(d => d.id).ToArray();
        if (missing.Length == 0) return;

        Debug.Log("[XORWIRE] Installing dependencies: " + string.Join(", ", missing));
        Client.AddAndRemove(missing, null);
    }
}
