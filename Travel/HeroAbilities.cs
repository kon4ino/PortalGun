using System.Linq;
using HutongGames.PlayMaker;
using ActivateGameObject = HutongGames.PlayMaker.Actions.ActivateGameObject;
using UnityEngine;

namespace PortalGun.Travel
{
    internal static class HeroAbilities
    {
        private const string SuperdashFsmName = "Superdash";
        private const string SuperdashCancelState = "Air Cancel";
        private const string CurrentSpeedVariable = "Current SD Speed";
        private const string RightSpeedVariable = "Superdash Speed";
        private const string LeftSpeedVariable = "Superdash Speed neg";

        private const string SpellFsmName = "Spell Control";
        private const string QuakeFinishState = "Quake Finish";
        private static readonly string[] QuakeLandStates = { "Quake1 Land", "Q2 Land", "Q2 Pillar" };

        public static void StopSuperDash(HeroController hero)
        {
            PlayMakerFSM fsm = FindFsm(hero, SuperdashFsmName);
            if (fsm == null)
                return;

            RepairSpeedConstants(fsm);
            if (HasState(fsm, SuperdashCancelState))
                fsm.SetState(SuperdashCancelState);
        }

        public static void ContinueSuperDash(HeroController hero, float direction)
        {
            if (direction > 0f)
                hero.FaceRight();
            else
                hero.FaceLeft();
            HeroMotion.SetSuperDashDirection(direction);

            PlayMakerFSM fsm = FindFsm(hero, SuperdashFsmName);
            if (fsm == null)
                return;

            FsmFloat speed = fsm.FsmVariables.GetFsmFloat(CurrentSpeedVariable);
            bool flyingWrongWay = speed != null && Mathf.Abs(speed.Value) > 0.1f && Mathf.Sign(speed.Value) != direction;
            if (flyingWrongWay)
                speed.Value = -speed.Value;

            RepairSpeedConstants(fsm);
        }

        public static void StopQuake(HeroController hero)
        {
            PlayMakerFSM fsm = FindFsm(hero, SpellFsmName);
            if (fsm == null)
            {
                PortalGunMod.LogInfo($"[Dive] FSM '{SpellFsmName}' not found");
                return;
            }

            HideQuakeEffects(fsm);

            if (HasState(fsm, QuakeFinishState))
                fsm.SetState(QuakeFinishState);
            else
                PortalGunMod.LogInfo($"[Dive] state '{QuakeFinishState}' not found");

            hero.StartAnimationControl();
        }

        private static void HideQuakeEffects(PlayMakerFSM fsm)
        {
            foreach (string stateName in QuakeLandStates)
            {
                FsmState state = fsm.FsmStates.FirstOrDefault(st => st.Name == stateName);
                if (state == null)
                    continue;

                foreach (FsmStateAction action in state.Actions)
                {
                    if (action is not ActivateGameObject activate || activate.activate.Value)
                        continue;

                    GameObject target = fsm.Fsm.GetOwnerDefaultTarget(activate.gameObject);
                    if (target != null)
                        target.SetActive(false);
                }
            }
        }

        private static void RepairSpeedConstants(PlayMakerFSM fsm)
        {
            FsmFloat right = fsm.FsmVariables.GetFsmFloat(RightSpeedVariable);
            FsmFloat left = fsm.FsmVariables.GetFsmFloat(LeftSpeedVariable);

            if (right != null && right.Value < 0f)
                right.Value = -right.Value;
            if (left != null && left.Value > 0f)
                left.Value = -left.Value;
        }

        private static PlayMakerFSM FindFsm(HeroController hero, string name) =>
            hero.GetComponents<PlayMakerFSM>().FirstOrDefault(fsm => fsm.FsmName == name);

        private static bool HasState(PlayMakerFSM fsm, string name) => fsm.FsmStates.Any(state => state.Name == name);
    }
}
