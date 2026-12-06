using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using HPHelper;

namespace NewGameMode
{
    // Provisional scripts for designs not yet present in BaseMeme.txt.
    // XML can reference Meme_<id> after the ID is confirmed.


    [Serializable]
    public sealed class Meme_501 : MissingMemeScript
    {
        public override void OnGet()
        {
            base.OnGet();
            var first = MemeManager.instance.current_list.FirstOrDefault(m => m.metaInfo.id == 501 && m != model);
            if (first != null) MissingMemeRuntime.WriteInt(this, MissingMemeRuntime.ReadInt(first.script));
        }
        public override void OnStageStart()
        {
            var copies = MemeManager.instance.current_list.Where(m => m.metaInfo.id == 501).ToList();
            if (copies.Count == 0 || copies[0] != model) return;
            int roll = MissingMemeRuntime.RollBiased(Harmony_Patch.customRandom, 4, 3, .05f * MissingMemeRuntime.DiceRollCount);
            MissingMemeRuntime.DiceRollCount++;
            foreach (var copy in copies) MissingMemeRuntime.WriteInt(copy.script, roll);
            MissingMemeRuntime.AnnounceMeme("rlui_meme_dice4", roll);
            Harmony_Patch.logger.Info("Meme81 entropy roll=" + roll);
        }
        public override float WonderTimes()
        {
            switch (MissingMemeRuntime.ReadInt(this) % 10)
            {
                case 1: return -.50f;
                case 2: return -.25f;
                case 3: return .25f;
                case 4: return 1f;
                default: return 0f;
            }
        }
    }

    [Serializable]
    public sealed class Meme_502 : MissingMemeScript
    {
        public override void OnGet()
        {
            base.OnGet();
            var first = MemeManager.instance.current_list.FirstOrDefault(m => m.metaInfo.id == 502 && m != model);
            if (first != null) MissingMemeRuntime.WriteInt(this, MissingMemeRuntime.ReadInt(first.script));
        }
        public override void OnStageStart()
        {
            var copies = MemeManager.instance.current_list.Where(m => m.metaInfo.id == 502).ToList();
            if (copies.Count == 0 || copies[0] != model) return;
            int roll = MissingMemeRuntime.RollBiased(Harmony_Patch.customRandom, 6, 4, .10f * MissingMemeRuntime.DiceRollCount);
            MissingMemeRuntime.DiceRollCount++;
            foreach (var copy in copies) MissingMemeRuntime.WriteInt(copy.script, roll);
            MissingMemeRuntime.AnnounceMeme("rlui_meme_dice6", roll);
            if (roll == 6) DayLoop.ShowMemeChoices(3, 3, "Meme_502.roll6", copies.Count);
            Harmony_Patch.logger.Info("Meme82 entropy roll=" + roll);
        }
    }

    [Serializable]
    public sealed class Meme_503 : MissingMemeScript
    {
        static void RefreshStats(int roll, int copies)
        {
            foreach (var agent in AgentManager.instance.GetAgentList())
            {
                if (agent == null) continue;
                foreach (var old in agent.GetUnitBufList().OfType<MemeEntropyStatBuf>().ToArray()) agent.RemoveUnitBuf(old);
                if (roll > 0 && copies > 0) agent.AddUnitBuf(new MemeEntropyStatBuf(agent, roll * .25f * copies));
            }
        }
        public override void OnGet()
        {
            base.OnGet();
            var copies = MemeManager.instance.current_list.Where(m => m.metaInfo.id == 503).ToList();
            if (copies.Count > 1) MissingMemeRuntime.WriteInt(this, MissingMemeRuntime.ReadInt(copies[0].script));
            RefreshStats(MissingMemeRuntime.ReadInt(this), copies.Count);
        }
        public override void OnRelease()
        {
            var copies = MemeManager.instance.current_list.Where(m => m.metaInfo.id == 503).ToList();
            RefreshStats(copies.Count == 0 ? 0 : MissingMemeRuntime.ReadInt(copies[0].script), copies.Count);
        }
        public override void OnStageStart()
        {
            var copies = MemeManager.instance.current_list.Where(m => m.metaInfo.id == 503).ToList();
            if (copies.Count == 0 || copies[0] != model) return;
            int roll = MissingMemeRuntime.RollBiased(Harmony_Patch.customRandom, 8, 5, .15f * MissingMemeRuntime.DiceRollCount);
            MissingMemeRuntime.DiceRollCount++;
            foreach (var copy in copies) MissingMemeRuntime.WriteInt(copy.script, roll);
            RefreshStats(roll, copies.Count);
            MissingMemeRuntime.AnnounceMeme("rlui_meme_dice8", roll);
            Harmony_Patch.logger.Info("Meme83 entropy roll=" + roll + " multiplier=" + (roll * .25f * copies.Count));
        }
        public override void OnGiveDamage(UnitModel actor, UnitModel target, ref DamageInfo dmg)
        {
            if (!(actor is AgentModel)) return;
            var copies = MemeManager.instance.current_list.Where(m => m.metaInfo.id == 503).ToList();
            if (copies.Count == 0 || copies[0] != model) return;
            int roll = MissingMemeRuntime.ReadInt(this);
            if (roll > 0) { float multiplier = roll * .25f * copies.Count; dmg.min *= multiplier; dmg.max *= multiplier; }
        }
    }

    [Serializable]
    public sealed class Meme_504 : MissingMemeScript
    {
        float timer;
        float nextCrack;
        float crack;
        bool fired;
        bool dying;
        bool uncracking;
        bool protectedByAllIn;
        CameraFilterPack_TV_BrokenGlass filter;

        public override void OnInit()
        {
            if (Meme_GameDataRead() == null) ResetCylinder();
        }
        public override void OnGet()
        {
            base.OnGet();
            if (Meme_GameDataRead() == null) ResetCylinder();
        }
        public override void OnStageStart()
        {
            timer = 2f;
            nextCrack = 1f;
            crack = 0f;
            fired = false;
            dying = false;
            uncracking = false;
            protectedByAllIn = false;
            filter = null;
        }
        public override void OnFixedUpdate()
        {
            if (!fired)
            {
                timer -= Time.deltaTime;
                if (timer <= 0f)
                {
                    fired = true;
                    PopCylinder();
                }
                return;
            }
            if (!dying) return;
            timer += Time.deltaTime;
            if (protectedByAllIn && !uncracking && timer >= 3f)
            {
                while (nextCrack <= 3f) { crack += 32f; nextCrack += 1f; }
                ApplyCrack();
                uncracking = true;
                nextCrack = 3.5f;
            }
            if (!uncracking)
            {
                while (timer >= nextCrack)
                {
                    crack += 32f;
                    nextCrack += 1f;
                    ApplyCrack();
                }
            }
            else
            {
                while (timer >= nextCrack && crack > 0f) { crack = Mathf.Max(0f, crack - 32f); nextCrack += .5f; }
                ApplyCrack();
                if (crack <= 0f)
                {
                    dying = false;
                    if (filter != null) UnityEngine.Object.Destroy(filter);
                    filter = null;
                    EnergyAndOverload_Patch.AddRougeLikeConversation("All In模因已摧毁。");
                    Harmony_Patch.logger.Info("Meme84 roulette death absorbed by Meme85; glass restored");
                }
            }
            if (!protectedByAllIn && timer >= 5f)
            {
                dying = false;
                MissingMemeRuntime.ForceFailure("roulette-hit");
            }
        }
        void ResetCylinder()
        {
            var cylinder = new List<int> { 0, 0, 0, 0, 0, 0 };
            cylinder[Harmony_Patch.customRandom.NextInt(0, cylinder.Count)] = 1;
            Meme_GameDataSave(cylinder);
        }
        void PopCylinder()
        {
            var cylinder = Meme_GameDataRead() as List<int>;
            if (cylinder == null || cylinder.Count == 0) { ResetCylinder(); cylinder = Meme_GameDataRead() as List<int>; }
            StartGunshot();
            int bullet = cylinder[0]; cylinder.RemoveAt(0); Meme_GameDataSave(cylinder);
            MissingMemeRuntime.AnnounceMeme(bullet == 0 ? "rlui_meme_roulette_blank" : "rlui_meme_roulette_hit");
            if (bullet == 0)
            {
                MissingMemeRuntime.DiceRollCount += 5;
                Harmony_Patch.logger.Info("Meme84 roulette blank");
                return;
            }
            SoundEffectPlayer.PlayOnce("glass", Vector2.zero);
            filter = Camera.main == null ? null : Camera.main.gameObject.GetComponent<CameraFilterPack_TV_BrokenGlass>();
            if (filter == null && Camera.main != null) filter = Camera.main.gameObject.AddComponent<CameraFilterPack_TV_BrokenGlass>();
            dying = true; crack = 0f; timer = 0f; nextCrack = 1f; ApplyCrack();
            if (MissingMemeRuntime.Has(505))
            {
                protectedByAllIn = MemeManager.instance.TryRemoveMemeInstance(MemeManager.instance.current_list.First(m => m.metaInfo.id == 505).instanceId);
                if (protectedByAllIn) Harmony_Patch.logger.Info("Meme84 roulette death absorbed by Meme85");
            }
            else Harmony_Patch.logger.Info("Meme84 roulette live bullet");
        }
        void ApplyCrack()
        {
            if (filter == null) return;
            filter.Broken_Small = Mathf.Clamp(crack, 0f, 128f);
            filter.Broken_Medium = Mathf.Clamp(crack - 32f, 0f, 128f);
            filter.Broken_High = Mathf.Clamp(crack - 64f, 0f, 128f);
            filter.Broken_Big = Mathf.Clamp(crack - 96f, 0f, 128f);
        }
        void StartGunshot()
        {
            if (GameManager.currentGameManager != null) GameManager.currentGameManager.StartCoroutine(LoadGunshot());
        }
        IEnumerator LoadGunshot()
        {
            string path = Path.Combine(Harmony_Patch.path, "Audio/Roulette.wav");
            if (!File.Exists(path)) yield break;
            WWW request = new WWW(new Uri(path).AbsoluteUri);
            yield return request;
            if (request.error == null && request.GetAudioClip(false, false, (UnityEngine.AudioType)20) != null)
                AudioSource.PlayClipAtPoint(request.GetAudioClip(false, false, (UnityEngine.AudioType)20), Camera.main == null ? Vector3.zero : Camera.main.transform.position);
            request.Dispose();
        }
    }

    [Serializable]
    public sealed class Meme_505 : MissingMemeScript
    {
    }
}
