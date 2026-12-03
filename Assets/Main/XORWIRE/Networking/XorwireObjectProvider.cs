using Fusion;

using UnityEngine;
using UnityEngine.SceneManagement;

using System.Collections.Generic;

namespace Xorwire.Network
{
    public class XorwireObjectProvider : NetworkObjectProviderDefault
    {
        private readonly HashSet<NetworkObject> sceneObjects = new();
        private readonly Dictionary<NetworkObject, Scene> originalScenes = new();
        private readonly HashSet<NetworkObject> preservedObjects = new();

        private NetworkPrefabId? playerPrefabId;
        private readonly Stack<NetworkObject> playerPool = new();

        public void StartGame()
        {
            Shutdown();

            sceneObjects.Clear();
            originalScenes.Clear();

            foreach (NetworkObject no in FindObjectsByType<NetworkObject>(FindObjectsInactive.Include))
            {
                if (no == null || (no.Runner != null && !no.Runner.IsShutdown)) continue;
                if (playerPool.Contains(no)) continue;

                sceneObjects.Add(no);
                originalScenes[no] = no.gameObject.scene;
            }
        }

        public void Shutdown()
        {
            foreach (NetworkObject no in preservedObjects)
            {
                if (no == null)
                    continue;

                GameObject go = no.gameObject;

                if (originalScenes.TryGetValue(no, out Scene original) && original.IsValid() && go.scene != original && go.transform.parent == null)
                    SceneManager.MoveGameObjectToScene(go, original);
            }

            preservedObjects.Clear();
        }

        private void EnsurePlayerPrefabId(NetworkRunner runner)
        {
            if(playerPrefabId.HasValue) return;

            playerPrefabId = GetPrefabId(runner, (NetworkObjectGuid)XorwireNetwork.PlayerPrefab);
        }

        private bool IsPlayerPrefab(in NetworkObjectTypeId typeId)
        {
            if (!typeId.IsPrefab) return false;
            if (!playerPrefabId.HasValue) return false;

            return typeId.AsPrefabId == playerPrefabId.Value;
        }

        public override NetworkObjectAcquireResult AcquireInstance(NetworkRunner runner, in NetworkObjectAcquireContext context, out NetworkObject instance)
        {
            EnsurePlayerPrefabId(runner);

            if (IsPlayerPrefab(context.TypeId) && playerPool.Count > 0)
            {
                instance = playerPool.Pop();
                if(instance.TryGetComponent(out XorwireNetPlayer player))
                    player.ResetPlayer();
                instance.gameObject.SetActive(true);
                return NetworkObjectAcquireResult.Success;
            }

            return base.AcquireInstance(runner, context, out instance);
        }

        public override void ReleaseInstance(NetworkRunner runner, in NetworkObjectReleaseContext context)
        {
            EnsurePlayerPrefabId(runner);

            NetworkObject instance = context.Object;
            if (instance == null) return;

            if (sceneObjects.Contains(instance) || context.TypeId.IsSceneObject)
            {
                preservedObjects.Add(instance);
                if (!originalScenes.ContainsKey(instance))
                    originalScenes[instance] = instance.gameObject.scene;
                return;
            }

            if (IsPlayerPrefab(context.TypeId))
            {
                instance.gameObject.SetActive(false);
                playerPool.Push(instance);
                return;
            }

            if(context.IsBeingDestroyed) return;

            base.ReleaseInstance(runner, context);
        }
    }
}