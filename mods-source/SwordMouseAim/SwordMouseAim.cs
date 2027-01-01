using System;
using System.Collections.Generic;
using System.Reflection;
using AssemblyCommand;
using Battlefield;
using Battlefield.AI.Node;
using Battlefield.Appearance;
using Battlefield.Movement;
using Battlefield.Player;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using Chess.System;
using HarmonyLib;
using Nekoko.PadInput;
using SpellSystem;
using SpellSystem.Node;
using UnityEngine;

[assembly: AssemblyVersion("1.0.0.0")]

namespace SwordMouseAim
{
    [BepInPlugin("user.elvenwatcher.swordmouseaim", "Elven Watcher Sword Mouse Aim", "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled;
        private static ConfigEntry<KeyCode> _toggle;
        private string _toast;
        private float _toastUntil;

        internal static readonly Type[] PatchTypes = { typeof(AttackSteps), typeof(Facing) };

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true, "Обычные удары мечом идут в сторону мыши, а не движения.");
            _toggle = Config.Bind("General", "ToggleKey", KeyCode.F10, "Включить или выключить наведение меча мышью.");
            var harmony = new Harmony("user.elvenwatcher.swordmouseaim");
            int ok = 0;
            foreach (Type t in PatchTypes)
            {
                try { harmony.CreateClassProcessor(t).Patch(); ok++; }
                catch (Exception e) { Log.LogError("Патч " + t.Name + " не применился: " + e); }
            }
            Log.LogInfo("Готово. Патчей применено: " + ok + "/" + PatchTypes.Length);
        }

        private void Update()
        {
            if (!UnityInput.Current.GetKeyDown(_toggle.Value)) { return; }
            Enabled.Value = !Enabled.Value;
            _toast = Enabled.Value ? "Меч бьёт в сторону мыши" : "Меч бьёт в сторону движения";
            _toastUntil = Time.unscaledTime + 2.5f;
        }

        private void OnGUI()
        {
            if (Time.unscaledTime >= _toastUntil) { return; }
            float s = Mathf.Max(1f, Screen.height / 1080f * 1.25f);
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            GUI.Box(new Rect(Screen.width / s / 2f - 170f, 60f, 340f, 28f), _toast);
            GUI.matrix = old;
        }
    }

    internal static class Aim
    {
        private const int Swordsman = 1; // BattlefieldContext.playerAbilityIndex: 1 sword, 2 bow, 3 staff

        internal static float SwingUntil;

        internal static bool IsSwordAttack(SpellContext spell, BattlefieldTransferCmpt battlefield)
        {
            if (spell == null || spell.playerAbilityRuntimeData == null || spell.playerAbilityRuntimeData.skillDefinition == null) { return false; }
            if (spell.playerAbilityRuntimeData.abilityType == PlayerAbilityType.Article) { return false; }
            return spell.playerAbilityRuntimeData.skillDefinition.correspondButton == AbilityCorrespondButton.LeftMouse
                && battlefield != null && battlefield.battlefieldContext != null && battlefield.battlefieldContext.playerAbilityIndex == Swordsman;
        }

        // Unit vector from the character to the cursor (or right stick), through the game's own aim assist options.
        internal static bool TryDirection(GladiatorCmpt player, GolemPhysicsCmpt physics, ControlDashboardCmpt controls, out Vector3 direction)
        {
            direction = Vector3.zero;
            if (player == null || physics == null || physics.firePoint == null || controls == null) { return false; }
            Vector3 d;
            if (controls.aimFromGamepad) { d = controls.aimDirection; }
            else
            {
                Camera camera = Camera.main;
                if (camera == null) { return false; }
                d = camera.ScreenToWorldPoint(controls.mousePosition) - physics.firePoint.position;
            }
            d.z = 0f;
            if (d.sqrMagnitude < 0.0001f) { return false; }
            d = GamepadAimAssist.Resolve(player, physics, d, controls.aimFromGamepad);
            d.z = 0f;
            if (d.sqrMagnitude < 0.0001f) { return false; }
            direction = d.normalized;
            return true;
        }

        internal static void Face(GolemMovementCmpt movement, GolemAppearanceCmpt appearance, Vector3 d)
        {
            movement.lookDirection = d;
            movement.fireDir = d;
            appearance.arrowDir = d;
            if (!appearance.useDirectionRotation && d.x != 0f) { appearance.isFlip = d.x > 0f; }
        }
    }

    // Every step of an attack that reads a direction: it sees the cursor instead of the movement keys.
    [HarmonyPatch]
    internal static class AttackSteps
    {
        internal static readonly Type[] Nodes =
        {
            typeof(LockOnTargetNode), typeof(AppendMoveRequestNode), typeof(AppendJumpRequestNode), typeof(AppendDirectTraceRequestNode),
            typeof(AppendMoveToTargetRequestNode), typeof(AppendJumpToTargetRequestNode), typeof(AppendDirectTraceToTargetRequestNode),
            typeof(InstantiateProjectileNode), typeof(InstantiateAnticipateNode), typeof(InstantiateAnticipateAndProjectileNode),
            typeof(InstantiateEffectNode), typeof(SendDamageNode), typeof(SendRequestNode), typeof(SendRandomRequestNode),
            typeof(SendWeaponPassiveNode), typeof(SendEventToNearbyEnemiesNode)
        };

        internal struct State
        {
            internal ControlDashboardCmpt Controls;
            internal Vector2 Keys;
            internal Vector3 Direction;
        }

        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (Type t in Nodes) { yield return AccessTools.DeclaredMethod(t, "Run", new[] { typeof(SpellSensorRunData) }); }
        }

        private static void Prefix(SpellSensorRunData __0, out State __state)
        {
            __state = default(State);
            SpellSensorRunData data = __0; // the parameter has different names in different steps
            if (!Plugin.Enabled.Value || data == null || data.owner == null || !Aim.IsSwordAttack(data.spellContext, data.battlefieldTransfer)) { return; }
            GladiatorCmpt player = data.owner.GetCmpt<GladiatorCmpt>();
            if (player == null || !player.isPlayer) { return; }
            GolemMovementCmpt movement = data.owner.GetCmpt<GolemMovementCmpt>();
            GolemAppearanceCmpt appearance = data.owner.GetCmpt<GolemAppearanceCmpt>();
            Vector3 d;
            if (movement == null || appearance == null || !Aim.TryDirection(player, data.owner.GetCmpt<GolemPhysicsCmpt>(), data._controlDashboard, out d)) { return; }

            Aim.Face(movement, appearance, d);
            Aim.SwingUntil = Time.time + 0.15f;
            __state.Controls = data._controlDashboard;
            __state.Keys = data._controlDashboard.direction;
            __state.Direction = d;
            data._controlDashboard.direction = d;
        }

        private static void Postfix(object __instance, SpellSensorRunData __0, State __state)
        {
            // Whatever aiming mode the step is set to, the swing keeps the cursor direction.
            if (__state.Controls != null && __instance is LockOnTargetNode)
            {
                Aim.Face(__0.owner.GetCmpt<GolemMovementCmpt>(), __0.owner.GetCmpt<GolemAppearanceCmpt>(), __state.Direction);
            }
        }

        // A finalizer also runs after an exception, so the movement keys are always given back.
        private static void Finalizer(State __state)
        {
            if (__state.Controls != null) { __state.Controls.direction = __state.Keys; }
        }
    }

    // The game re-applies the facing every physics step; keep it on the cursor while the swing lasts.
    [HarmonyPatch(typeof(GolemMovementSub), "UpdateGolemMove")]
    internal static class Facing
    {
        private static void Postfix(GolemMovementCmpt movement, GolemAppearanceCmpt appearance, GolemPhysicsCmpt physics, GladiatorCmpt gladiator,
            BattlefieldTransferCmpt ____battlefieldTransferCmpt, ControlDashboardCmpt ____controlDashboard)
        {
            if (!Plugin.Enabled.Value || gladiator == null || !gladiator.isPlayer) { return; }
            bool swinging = appearance.inLockOn
                ? Aim.IsSwordAttack(appearance.lockOnOwner.context as SpellContext, ____battlefieldTransferCmpt)
                : Time.time < Aim.SwingUntil;
            Vector3 d;
            if (!swinging || !Aim.TryDirection(gladiator, physics, ____controlDashboard, out d)) { return; }
            Aim.Face(movement, appearance, d);
            if (appearance.factionIndicatorDisplay != 0 && appearance.circleArrow != null)
            {
                appearance.circleArrow.rotation = Quaternion.Euler(-54.64f, 0f, NekokoFunc.VectorToRotate(d));
            }
        }
    }
}
