using HarmonyLib;
using ProjectM;
using Unity.Collections;
using Unity.Entities;

namespace ZUI.Patches
{
    /// <summary>
    /// Patches ClientBootstrapSystem.OnUpdate to block all game inputs during active ZUI interactions.
    /// Only mutates ECS input-blocking components when the block state changes.
    /// </summary>
    [HarmonyPatch(typeof(ClientBootstrapSystem), nameof(ClientBootstrapSystem.OnUpdate))]
    public static class InputSystemUpdatePatch
    {
        private static bool _previousBlockState = false;

        [HarmonyPrefix]
        public static void Prefix(ClientBootstrapSystem __instance)
        {
            try
            {
                var shouldBlock = InputBlocking.ZUIInputBlocker.ShouldBlock;

                // CRITICAL: Only do something if the block state has CHANGED
                if (shouldBlock == _previousBlockState)
                {
                    return; // No change, do nothing
                }

                UnityEngine.Debug.Log($"[ZUI] Block state changed: {_previousBlockState} -> {shouldBlock}");

                var entityManager = __instance.EntityManager;
                var playerQuery = entityManager.CreateEntityQuery(
                    ComponentType.ReadOnly<PlayerCharacter>(),
                    ComponentType.ReadOnly<EntityInput>()
                );

                if (playerQuery.IsEmpty)
                {
                    playerQuery.Dispose();
                    return;
                }

                var playerEntities = playerQuery.ToEntityArray(Allocator.Temp);

                foreach (var playerEntity in playerEntities)
                {
                    if (shouldBlock)
                    {
                        // BLOCK: Add only the input-specific component. Do not add
                        // Unity.Entities.Disabled, because disabled entities drop out of
                        // this query and can be impossible to restore from this patch.
                        if (!entityManager.HasComponent<InputActionsDisabled>(playerEntity))
                        {
                            entityManager.AddComponentData(playerEntity, new InputActionsDisabled());
                            UnityEngine.Debug.Log("[ZUI] Added InputActionsDisabled");
                        }
                    }
                    else
                    {
                        // UNBLOCK: Remove only the component this patch owns.
                        if (entityManager.HasComponent<InputActionsDisabled>(playerEntity))
                        {
                            entityManager.RemoveComponent<InputActionsDisabled>(playerEntity);
                            UnityEngine.Debug.Log("[ZUI] Removed InputActionsDisabled");
                        }
                    }
                }

                playerEntities.Dispose();
                playerQuery.Dispose();
                _previousBlockState = shouldBlock;
            }
            catch (System.Exception ex)
            {
                UnityEngine.Debug.LogError($"[ZUI] Error in input blocking: {ex}");
            }
        }
    }
}
