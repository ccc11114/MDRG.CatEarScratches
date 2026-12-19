using System;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Live2D.Cubism.Core;
using Live2D.Cubism.Framework.Physics;
using Live2D.Cubism.Framework.Raycasting;
using Live2D.Cubism.Rendering;
using UnityEngine;
using Headpat = Live2DInteractableLimbUsage<Live2DInteractionController>;

namespace CatEarScratches;

// Harmony calls these methods before (Prefix) or after (Postfix) the game's own ones.
internal static class Hooks
{
    private static EarScratching _active;   // exists only while a scene with head pats is open

    [HarmonyPostfix, HarmonyPatch(typeof(NewInteractBrainState), nameof(NewInteractBrainState.EnterState))]
    private static void InteractEnter(NewInteractBrainState __instance) => Start(__instance.Controller, __instance._headpatInteractable, cuddling: false);

    [HarmonyPrefix, HarmonyPatch(typeof(NewInteractBrainState), nameof(NewInteractBrainState.ExitState))]
    private static void InteractExit(NewInteractBrainState __instance) => Stop(__instance.Controller);

    [HarmonyPostfix, HarmonyPatch(typeof(CuddleBrainState), nameof(CuddleBrainState.EnterState))]
    private static void CuddleEnter(CuddleBrainState __instance) => Start(__instance.Controller, __instance._headpatInteractable, cuddling: true);

    [HarmonyPrefix, HarmonyPatch(typeof(CuddleBrainState), nameof(CuddleBrainState.ExitState))]
    private static void CuddleExit(CuddleBrainState __instance) => Stop(__instance.Controller);

    // Every frame, just before the game moves the model toward its parameter targets.
    [HarmonyPrefix, HarmonyPatch(typeof(Live2DController), nameof(Live2DController.OnLateUpdate))]
    private static void LateUpdate(Live2DController __instance) => Run(s => s.Step(__instance));

    // The game looks for what is under the mouse.
    [HarmonyPrefix, HarmonyPatch(typeof(Live2DRaycaster), nameof(Live2DRaycaster.Raycast))]
    private static void BeforeRaycast(CubismModel model) => Run(s => s.BeforeRaycast(model));

    [HarmonyPostfix, HarmonyPatch(typeof(Live2DRaycaster), nameof(Live2DRaycaster.Raycast))]
    private static void AfterRaycast(CubismModel model, ref Il2CppSystem.Collections.Generic.List<CubismRaycastHit> output)
    {
        var hits = output;
        Run(s => s.AfterRaycast(model, hits));
    }

    [HarmonyPrefix, HarmonyPatch(typeof(CubismPhysicsController), nameof(CubismPhysicsController.OnLateUpdate))]
    private static void BeforePhysics(CubismPhysicsController __instance) => Run(s => s.BeforePhysics(__instance));

    [HarmonyPostfix, HarmonyPatch(typeof(CubismPhysicsController), nameof(CubismPhysicsController.OnLateUpdate))]
    private static void AfterPhysics(CubismPhysicsController __instance) => Run(s => s.AfterPhysics(__instance));

    // The game has written new vertices of one drawable.
    [HarmonyPostfix, HarmonyPatch(typeof(CubismRenderer), nameof(CubismRenderer.OnDrawableVertexPositionsDidChange))]
    private static void VerticesWritten(CubismRenderer __instance, Il2CppStructArray<Vector3> newVertexPositions) => Run(s => s.Remember(__instance, newVertexPositions));

    // Both methods can be the last one before the picture is drawn, so we repaint after each.
    [HarmonyPostfix, HarmonyPatch(typeof(CubismRenderController), nameof(CubismRenderController.OnDynamicDrawableData))]
    private static void AfterModelUpdate(CubismRenderController __instance) => Run(s => s.Paint(__instance));

    [HarmonyPostfix, HarmonyPatch(typeof(CubismRenderController), nameof(CubismRenderController.OnLateUpdate))]
    private static void AfterRenderUpdate(CubismRenderController __instance) => Run(s => s.Paint(__instance));

    private static void Start(Live2DInteractionController controller, Headpat headpat, bool cuddling)
    {
        Run(s => s.Stop());
        _active = null;
        try
        {
            _active = new EarScratching(controller, headpat, cuddling);
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError(e);
        }
    }

    private static void Stop(Live2DInteractionController controller)
    {
        if (_active == null || !_active.Uses(controller)) return;
        Run(s => s.Stop());
        _active = null;
    }

    // If our code breaks, for example after a game update, the mod switches itself off and the game goes on.
    private static void Run(Action<EarScratching> action)
    {
        if (_active == null) return;
        try
        {
            action(_active);
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError(e);
            _active = null;
            Purr.Stop();
        }
    }
}
