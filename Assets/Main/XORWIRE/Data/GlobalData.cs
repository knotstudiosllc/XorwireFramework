using UnityEngine;

namespace Xorwire.Data
{
    using Xorwire.Player;

    [CreateAssetMenu(fileName = "XWGlobalData", menuName = "XORWIRE/Global Data")]
    public class GlobalData : ScriptableObject
    {
        private const string ResourcePath = "XWGlobalData";

        [SerializeField] private PlayerAvatar playerAvatar;
        public static PlayerAvatar PlayerAvatar => Instance != null ? Instance.playerAvatar : null;

        private static GlobalData instance;
        public static GlobalData Instance
        {
            get { if (instance == null) Load(); return instance; }
        }

        // Loaded as soon as assemblies load, in the editor and in builds.
#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Load()
        {
            instance = Resources.Load<GlobalData>(ResourcePath);
            if (instance == null) XWLogger.LogError($"GlobalData missing: create one at Resources/{ResourcePath}.asset");
        }
    }
}
