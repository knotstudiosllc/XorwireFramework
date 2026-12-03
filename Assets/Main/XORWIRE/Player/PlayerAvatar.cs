using TMPro;

using UnityEngine;
using UnityEngine.XR;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

using System;
using System.Collections.Generic;

using Cysharp.Threading.Tasks;

using KnotStudios.XR;

namespace Xorwire.Player
{
    using Xorwire.Data;
    using Xorwire.Cosmetics;
    using Xorwire.Properties;
    using KnotStudios.Util;

    [Serializable]
    public struct Fur
    {
        public Renderer Renderer;

        [RendererMaterials(nameof(Renderer))]
        public int SkinnableMats;

        [RendererMaterials(nameof(Renderer))]
        public int ColoredMats;
        public string ColorProperty;

        public readonly int[] SkinnableMaterials
        {
            get => SkinnableMats.ToIndexArray();
        }

        public readonly int[] ColoredMaterials
        {
            get => ColoredMats.ToIndexArray();
        }
    }
    
    public class PlayerAvatar : MonoBehaviour
    {
        [Header("Visual")]
        [SerializeField] private List<Fur> furObjects;
        [SerializeField] private TMP_Text nameTag;
        [SerializeField] private SkinIndex skinIndex;

        [Space]

        [Header("Fingers")]
        [SerializeField] private List<Finger> fingers = new(6);
        [SerializeField] private float bendSpeed = 20f;

        [Space]
        
        [Header("Cosmetics")]
        [SerializeField] private List<CosmeticSlot> slots;
        [SerializeField] private List<Cosmetic> cosmetics;
        [SerializeField] private bool cosmeticsLoadOnlyWhenVisible = true;

        [Space]

        [Header("Avatar")]
        [SerializeField] private List<GameObject> localOnlyObjects = new();
        [SerializeField] private List<GameObject> remoteOnlyObjects = new();

        [Space]

        [Header("Health")]
        [SerializeField] private PlayerHealth playerHealth;
        public PlayerHealth PlayerHealth => playerHealth;

        [Space]

        public Transform head;
        public Transform leftHand;
        public Transform rightHand;


        private Renderer[] childRenderers;

        private bool IsRemoteAvatar;

        // hand posing
        public int FingerCount => fingers.Count;

        private Quaternion[][] baseRot;
        private Transform[][] bones;

        private bool isVisible = true;

        // skins
        private Material[][] originalMats;
        private SkinIndex.Skin currentSkin;

        private Color currentColor;

        // cosmetics
        private readonly Dictionary<byte, GameObject> spawnedCosmetics = new();
        private readonly Dictionary<(byte Slot, byte Id), GameObject> cosmeticPool = new();
        private readonly Dictionary<(byte, byte), Cosmetic> cosmeticMap = new();
        private readonly Dictionary<byte, byte> currentCosmeticIds = new();
        private readonly Dictionary<byte, int> pendingLoadIds = new();
        private static readonly Dictionary<string, AsyncOperationHandle<GameObject>> Handles = new();

        public IReadOnlyList<CosmeticSlot> SlotDefinitions => slots;
        public IReadOnlyList<Cosmetic> CosmeticDefinitions => cosmetics;

        private void Awake()
        {
            InitFur();
            InitCosmetics();
            CacheFingerBaseRotations();
        }

        public void InitObjects()
        {
            foreach(var obj in localOnlyObjects)
                obj.SetActive(!IsRemoteAvatar);
            foreach(var obj in remoteOnlyObjects)
                obj.SetActive(IsRemoteAvatar);
        }

        public void Init(bool isRemote, bool hasInput = false)
        {
            IsRemoteAvatar = isRemote;

            InitObjects();

            if (!isRemote)
                UpdateCosmetics(UniversalPlayerData.Cosmetics);
        }

        private void Update()
        {
            if(IsRemoteAvatar) return;

            UpdatePose();
            ApplyPose();
        }

        private void InitFur()
        {
            childRenderers = GetComponentsInChildren<Renderer>();

            originalMats = new Material[furObjects.Count][];
            for (int i = 0; i < furObjects.Count; i++)
                originalMats[i] = furObjects[i].Renderer.materials;

            UpdateSkin(null); // default skin

            UpdateFurColor(UniversalPlayerData.FurColor);
        }

        private void InitCosmetics()
        {
            cosmeticMap.Clear();

            if (slots == null || slots.Count == 0 || cosmetics == null || cosmetics.Count == 0)
                return;

            Dictionary<string, byte> slotNameToIndex = new(StringComparer.OrdinalIgnoreCase);
            Dictionary<GameObject, byte> slotObjectToIndex = new();

            for (int i = 0; i < slots.Count; i++)
            {
                CosmeticSlot slot = slots[i];
                if (slot == null) continue;

                byte slotId = (byte)i;

                if (!string.IsNullOrEmpty(slot.SlotName))
                    slotNameToIndex[slot.SlotName] = slotId;

                if (slot.SlotObject != null)
                    slotObjectToIndex[slot.SlotObject] = slotId;
            }

            Dictionary<byte, byte> slotCounters = new();

            for (int i = 0; i < cosmetics.Count; i++)
            {
                Cosmetic c = cosmetics[i];

                if (c == null || c.Slot == null)
                    continue;

                byte slotId = 0;
                bool foundSlot = false;

                if (!string.IsNullOrEmpty(c.Slot.SlotName) && slotNameToIndex.TryGetValue(c.Slot.SlotName, out slotId))
                {
                    foundSlot = true;
                }
                else if (c.Slot.SlotObject != null && slotObjectToIndex.TryGetValue(c.Slot.SlotObject, out slotId))
                {
                    foundSlot = true;
                }

                if (!foundSlot)
                {
                    if (!string.IsNullOrEmpty(c.Name) || !string.IsNullOrEmpty(c.Slot.SlotName))
                        XWLogger.LogWarning($"Cosmetic index {i} ('{c.Name}') references an unassigned or invalid slot ('{c.Slot.SlotName}').");
                    
                    continue;
                }

                byte currentId = slotCounters.GetValueOrDefault(slotId, (byte)0);
                var key = (slotId, currentId);

                if (!cosmeticMap.TryAdd(key, c))
                {
                    XWLogger.LogError($"Cosmetic ID collision: Slot {slotId}, ID {currentId}. Limit of 256 items per slot reached.");
                    continue;
                }

                if (currentId == byte.MaxValue)
                {
                    XWLogger.LogError($"Exceeded maximum limit of 256 cosmetics for slot index {slotId}.");
                    continue;
                }

                slotCounters[slotId] = (byte)(currentId + 1);
            }
        }
        
        public void UpdateNameTag(string newName)
        {
            nameTag.text = newName[..Mathf.Clamp(30, 0, newName.Length)];
        }
        
        public void UpdateFurColor(Color color)
        {
            color.r = Mathf.Clamp01(color.r);
            color.g = Mathf.Clamp01(color.g);
            color.b = Mathf.Clamp01(color.b);

            currentColor = color;

            if (currentSkin.IsValid && !currentSkin.colorableSkin) return;

            foreach (var fur in furObjects)
            {
                Material[] mats = fur.Renderer.materials;
                foreach (int mat in fur.ColoredMaterials)
                    if (mat < mats.Length) mats[mat].SetColor(fur.ColorProperty, color); // mask -1 ("Everything") yields all 32 bits
            }
        }

        public void UpdateSkin(string skin)
        {
            if (originalMats == null) return;

            currentSkin = string.IsNullOrEmpty(skin) || skinIndex == null ? default : skinIndex.Get(skin);

            for (int i = 0; i < furObjects.Count; i++)
            {
                Fur fur = furObjects[i];
                Material[] mats = fur.Renderer.materials;
                foreach (int mat in fur.SkinnableMaterials)
                {
                    if (mat >= mats.Length) break;
                    if (mats[mat] != originalMats[i][mat]) Destroy(mats[mat]);
                    mats[mat] = currentSkin.IsValid ? currentSkin.skinMaterial : originalMats[i][mat];
                }
                fur.Renderer.materials = mats;
            }

            UpdateFurColor(currentColor);
        }
        
        public void AlignToTransforms(Transform targetHead, Transform targetLeftHand, Transform targetRightHand)
        {
            head.SetPositionAndRotation(targetHead.position, targetHead.rotation);
            leftHand.SetPositionAndRotation(targetLeftHand.position, targetLeftHand.rotation);
            rightHand.SetPositionAndRotation(targetRightHand.position, targetRightHand.rotation);
        }
        
        public void ToggleVisibility(bool visible)
        {
            isVisible = visible;

            if (childRenderers != null)
            {
                for (int i = 0; i < childRenderers.Length; i++)
                {
                    if (childRenderers[i] != null)
                        childRenderers[i].enabled = visible;
                }
            }

            foreach (var cosmetic in spawnedCosmetics.Values)
            {
                if (cosmetic != null)
                    cosmetic.SetActive(visible);
            }
        }

        #region Hand Posing

        public void UpdatePose()
        {
            for (int i = 0; i < fingers.Count; i++)
            {
                Finger finger = fingers[i];
                bool left = finger.inputHand == Finger.InputHand.Left;
                float val = 0;

                switch (finger.inputType)
                {
                    case Finger.InputType.Grip:
                        val = XRInputs.GripValue(left);
                        break;
                    case Finger.InputType.Trigger:
                        val = XRInputs.TriggerValue(left);
                        break;
                    case Finger.InputType.Face:
                        val = (XRInputs.PrimaryDown(left) || XRInputs.SecondaryDown(left)) ? 1 : 0;
                        break;
                }

                finger.poseValue = Mathf.Lerp(finger.poseValue, val, Time.deltaTime * bendSpeed);
            }
        }

        public void LerpToPose(float[] poses)
        {
            for (int i = 0; i < FingerCount; i++)
                fingers[i].poseValue = Mathf.Lerp(fingers[i].poseValue, poses[i], Time.deltaTime * bendSpeed);
        }

        public void ApplyFromPose(float[] poses)
        {
            for (int i = 0; i < FingerCount; i++)
                fingers[i].poseValue = poses[i];
        }

        public float GetPoseValue(int i) => fingers[i].poseValue;

        public void ApplyPose()
        {
            for (int i = 0; i < fingers.Count; i++)
            {
                Transform[] chain = bones[i];
                if (chain.Length == 0) continue;

                Finger finger = fingers[i];
                Quaternion curl = Quaternion.AngleAxis(finger.poseValue * finger.maxCurlAngle, finger.curlAxis);
                for (int b = 0; b < chain.Length; b++)
                    chain[b].localRotation = baseRot[i][b] * curl;
            }
        }

        private Transform GetNextBoneChild(Transform current)
        {
            for (int i = 0; i < current.childCount; i++)
            {
                Transform child = current.GetChild(i);
                if (child.GetComponent<Collider>() != null || localOnlyObjects.Contains(child.gameObject) || remoteOnlyObjects.Contains(child.gameObject)) continue;
                return child;
            }
            return null;
        }
    
        private void CacheFingerBaseRotations()
        {
            bones = new Transform[fingers.Count][];
            baseRot = new Quaternion[fingers.Count][];

            for (int i = 0; i < fingers.Count; i++)
            {
                var chain = new List<Transform>();
                for (Transform bone = fingers[i].rootBone; bone != null; bone = GetNextBoneChild(bone))
                    chain.Add(bone);

                bones[i] = chain.ToArray();
                baseRot[i] = new Quaternion[chain.Count];
                for (int b = 0; b < chain.Count; b++)
                    baseRot[i][b] = chain[b].localRotation;
            }
        }

        [Serializable]
        public class Finger
        {
            public Transform rootBone;
            public InputType inputType;
            public InputHand inputHand;

            [Space]
            public Vector3 curlAxis = Vector3.forward;
            public float maxCurlAngle = 90f;

            public enum InputType { Grip, Trigger, Face }
            public enum InputHand { Right, Left }

            [HideInInspector] public float poseValue;
        }

        #endregion

        #region Cosmetics

        private static async UniTask<GameObject> GetOrLoad(AssetReferenceGameObject assetRef)
        {
            if (assetRef == null || !assetRef.RuntimeKeyIsValid())
            {
                XWLogger.LogError("Cosmetic has an invalid AssetReference.");
                return null;
            }

            string key = assetRef.RuntimeKey.ToString();

            if (!Handles.TryGetValue(key, out var handle))
            {
                handle = Addressables.LoadAssetAsync<GameObject>(assetRef.RuntimeKey);
                Handles[key] = handle;
            }

            try { await handle.ToUniTask(); }
            catch (Exception e) { XWLogger.LogError($"Addressable load threw for {key}: {e}"); }

            if (handle.Status != AsyncOperationStatus.Succeeded)
            {
                XWLogger.LogError($"Addressable load failed for {key}: {handle.OperationException}");
                Handles.Remove(key);
                if (handle.IsValid()) Addressables.Release(handle);
                return null;
            }

            return handle.Result;
        }

        public void UpdateCosmetics(IEnumerable<NetCosmetic> netCosmetics)
        {
            HashSet<byte> slotsToKeep = new();

            if (netCosmetics != null)
            {
                foreach (NetCosmetic netCosmetic in netCosmetics)
                {
                    slotsToKeep.Add(netCosmetic.Slot);

                    if (!TryGetCosmetic(netCosmetic, out Cosmetic cosmetic))
                        continue;

                    if (currentCosmeticIds.TryGetValue(netCosmetic.Slot, out byte currentId) && currentId == netCosmetic.Id)
                        continue;

                    Transform slotTransform = GetSlotTransform(netCosmetic.Slot);
                    if (slotTransform == null) continue;

                    pendingLoadIds[netCosmetic.Slot] = netCosmetic.Id;
                    DeactivateSlot(netCosmetic.Slot);
                    LoadCosmetic(netCosmetic.Slot, netCosmetic.Id, cosmetic, slotTransform).Forget();
                }
            }

            List<byte> slotsToRemove = new();
            foreach (byte slot in spawnedCosmetics.Keys)
            {
                if (!slotsToKeep.Contains(slot))
                    slotsToRemove.Add(slot);
            }

            foreach (byte slot in pendingLoadIds.Keys)
            {
                if (!slotsToKeep.Contains(slot))
                    slotsToRemove.Add(slot);
            }

            for (int i = 0; i < slotsToRemove.Count; i++)
            {
                byte slotId = slotsToRemove[i];
                pendingLoadIds.Remove(slotId);
                DeactivateSlot(slotId);
            }
        }

        private Transform GetSlotTransform(byte slotId)
        {
            if (slots != null && slotId < slots.Count && slots[slotId] != null && slots[slotId].SlotObject != null)
                return slots[slotId].SlotObject.transform;

            return null;
        }

        private void DeactivateSlot(byte slotId)
        {
            if (spawnedCosmetics.TryGetValue(slotId, out GameObject existing))
            {
                if (existing != null)
                    existing.SetActive(false);

                spawnedCosmetics.Remove(slotId);
            }
            currentCosmeticIds.Remove(slotId);
        }

        private bool TryGetCosmetic(NetCosmetic netCosmetic, out Cosmetic cosmetic)
        {
            return cosmeticMap.TryGetValue((netCosmetic.Slot, netCosmetic.Id), out cosmetic);
        }

        private async UniTaskVoid LoadCosmetic(byte slotId, byte cosmeticId, Cosmetic cosmetic, Transform parentTransform)
        {
            if (cosmetic.AddressableAsset == null || (!isVisible && cosmeticsLoadOnlyWhenVisible)) return;

            GameObject prefab = await GetOrLoad(cosmetic.AddressableAsset);

            if (this == null || parentTransform == null) return;

            if (!pendingLoadIds.TryGetValue(slotId, out int targetId) || targetId != cosmeticId)
                return;

            if (prefab == null) return;

            var poolKey = (slotId, cosmeticId);
            GameObject instance;

            if (cosmeticPool.TryGetValue(poolKey, out GameObject cachedInstance) && cachedInstance != null)
            {
                instance = cachedInstance;
            }
            else
            {
                instance = Instantiate(prefab, parentTransform);
                cosmeticPool[poolKey] = instance;
            }

            instance.transform.SetParent(parentTransform, false);
            instance.transform.SetLocalPositionAndRotation(cosmetic.PositionOffset, Quaternion.Euler(cosmetic.RotationOffset));
            instance.transform.localScale = cosmetic.ScaleOffset;
            instance.SetActive(isVisible);

            spawnedCosmetics[slotId] = instance;
            currentCosmeticIds[slotId] = cosmeticId;
            pendingLoadIds.Remove(slotId);
        }

        public void ClearCosmetics()
        {
            foreach (var cosmetic in cosmeticPool.Values)
            {
                if (cosmetic != null) Destroy(cosmetic);
            }
            cosmeticPool.Clear();
            spawnedCosmetics.Clear();
            currentCosmeticIds.Clear();
            pendingLoadIds.Clear();
        }

        public void BuildCatalog(out string[] slotNames, out List<(string name, byte id)>[] cosmeticsBySlot)
        {
            int slotCount = slots?.Count ?? 0;
            slotNames = new string[slotCount];
            cosmeticsBySlot = new List<(string, byte)>[slotCount];

            Dictionary<string, byte> slotNameToIndex = new(StringComparer.OrdinalIgnoreCase);
            Dictionary<GameObject, byte> slotObjectToIndex = new();

            for (int i = 0; i < slotCount; i++)
            {
                CosmeticSlot slot = slots[i];
                cosmeticsBySlot[i] = new List<(string, byte)>();
                slotNames[i] = (slot != null && !string.IsNullOrEmpty(slot.SlotName)) ? slot.SlotName : $"Slot {i}";

                if (slot == null) continue;
                if (!string.IsNullOrEmpty(slot.SlotName)) slotNameToIndex[slot.SlotName] = (byte)i;
                if (slot.SlotObject != null) slotObjectToIndex[slot.SlotObject] = (byte)i;
            }

            if (cosmetics == null) return;

            Dictionary<byte, byte> slotCounters = new();

            for (int i = 0; i < cosmetics.Count; i++)
            {
                Cosmetic c = cosmetics[i];
                if (c == null || c.Slot == null) continue;

                byte slotId = 0;
                bool foundSlot = false;

                if (!string.IsNullOrEmpty(c.Slot.SlotName) && slotNameToIndex.TryGetValue(c.Slot.SlotName, out slotId))
                    foundSlot = true;
                else if (c.Slot.SlotObject != null && slotObjectToIndex.TryGetValue(c.Slot.SlotObject, out slotId))
                    foundSlot = true;

                if (!foundSlot) continue;

                byte currentId = slotCounters.GetValueOrDefault(slotId, (byte)0);
                if (currentId == byte.MaxValue) continue;

                cosmeticsBySlot[slotId].Add((string.IsNullOrEmpty(c.Name) ? $"Item {currentId}" : c.Name, currentId));
                slotCounters[slotId] = (byte)(currentId + 1);
            }
        }

        #endregion
    
        private void OnDestroy()
        {
            ClearCosmetics();
        }
    }
}