using System;
using System.Collections.Generic;
using System.IO;
using HPHelper;
using UnityEngine;
using UnityEngine.UI;

namespace NewGameMode
{
    public enum DamagePresentationKind { Native, Additional, Critical, Reflection, True }

    public static class DamagePresentation
    {
        struct Presentation { public DamagePresentationKind kind; public bool real; }
        static Presentation current;
        static readonly Stack<Presentation> previous = new Stack<Presentation>();
        static readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();
        static readonly HashSet<string> missingIconLogs = new HashSet<string>();
        static bool pivotLogged;
        public static DamagePresentationKind Current { get { return current.kind; } }

        public static void Begin(DamageInfo damage)
        {
            previous.Push(current);
            var special = damage as RougeLikeDamageInfo;
            current = new Presentation { kind = DamagePresentationKind.Native, real = special != null && special.realDmg };
            if (special == null) return;
            if (special.rougeType == DamageType_RougeLike.ADDITIONAL) current.kind = DamagePresentationKind.Additional;
            else if (special.rougeType == DamageType_RougeLike.CRITICAL) current.kind = DamagePresentationKind.Critical;
            else if (special.rougeType == DamageType_RougeLike.REFLECTION) current.kind = DamagePresentationKind.Reflection;
            else if (special.realDmg) current.kind = DamagePresentationKind.True;
        }
        public static void End() { current = previous.Count == 0 ? new Presentation() : previous.Pop(); }

        [HPHelper(typeof(EffectLayer), "Apply", typeof(EffectInvoker), typeof(EffectLifetimeType), typeof(float)), HPPrefix]
        public static void ExtendSpecialLifetime(EffectInvoker script, ref float lifeTime)
        {
            if (ModeSafety.IsRogue && script is DamageEffect && (current.kind == DamagePresentationKind.Additional || current.kind == DamagePresentationKind.Critical)) lifeTime = 1.6f;
        }
        [HPHelper(typeof(DamageEffect), "Invoker", typeof(MovableObjectNode), typeof(RwbpType), typeof(int), typeof(DefenseInfo.Type), typeof(UnitModel)), HPPostfix]
        public static void DamageEffectByNode(DamageEffect __result, RwbpType type, int Damage) { try { Apply(__result, type, Damage); } catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] damage presentation failed " + ex); } }
        [HPHelper(typeof(DamageEffect), "Invoker", typeof(Vector3), typeof(RwbpType), typeof(int), typeof(DefenseInfo.Type), typeof(UnitModel)), HPPostfix]
        public static void DamageEffectByPosition(DamageEffect __result, RwbpType type, int Damage) { try { Apply(__result, type, Damage); } catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] damage presentation failed " + ex); } }

        static void Apply(DamageEffect effect, RwbpType type, int damage)
        {
            if (!ModeSafety.IsRogue || effect == null) return;
            // The native canvas is offset above the unit. Scaling the root also scales
            // that offset, so resize the entire visual around the frame's own centre.
            var visual = effect.transform.Find("Canvas/DamageFrame");
            if (visual != null)
            {
                visual.localScale *= SizeFactor(Mathf.Abs(damage));
                if (!pivotLogged) { S1Flow.Trigger("damage.visual.pivot", "anchor=DamageFrame rootOffsetPreserved=true"); pivotLogged = true; }
            }
            else Harmony_Patch.LogWarning("[LobotomyRougeLike] damage visual frame missing; size unchanged");
            ReplaceIcon(effect, current.kind, current.real, type);
            if (current.real)
            {
                Color color = new Color32(0x31, 0x85, 0x4e, 0xff);
                effect.DamageCount.color = color; effect.DamageContext.color = color;
                effect.DamageCount.gameObject.SetActive(true);
                effect.DefenseTypeText.enabled = false; effect.DefenseTypeInner.gameObject.SetActive(false);
            }
            if (current.kind == DamagePresentationKind.Additional || current.kind == DamagePresentationKind.Critical)
            {
                effect.Speed = 0f;
                var motion = effect.gameObject.GetComponent<RougeDamageMotion>() ?? effect.gameObject.AddComponent<RougeDamageMotion>();
                motion.Configure(effect, current.kind, visual);
            }
        }
        static float SizeFactor(int damage)
        {
            float factor = damage < 10 ? Mathf.Max(.10f, 1f - (10 - damage) * .04f) : 1f + (damage - 10) * .02f;
            return Mathf.Min(20f, factor);
        }
        static string ColorSuffix(RwbpType type) { switch (type) { case RwbpType.R: return "R"; case RwbpType.W: return "W"; case RwbpType.B: return "B"; case RwbpType.P: return "P"; default: return "True"; } }
        static void ReplaceIcon(DamageEffect effect, DamagePresentationKind kind, bool real, RwbpType type)
        {
            string name = kind == DamagePresentationKind.True ? "True" : kind == DamagePresentationKind.Additional ? "Additional_" + (real ? "True" : ColorSuffix(type)) : kind == DamagePresentationKind.Critical ? "Critical_" + (real ? "True" : ColorSuffix(type)) : kind == DamagePresentationKind.Reflection ? "Reflection_" + (real ? "True" : ColorSuffix(type)) : null;
            if (name == null) return;
            Sprite sprite;
            if (!icons.TryGetValue(name, out sprite))
            {
                string path = Path.Combine(Harmony_Patch.path, "Sprite/DamageIcons/" + name + ".png");
                try
                {
                    if (File.Exists(path)) { var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false); if (texture.LoadImage(File.ReadAllBytes(path))) sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f)); }
                }
                catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] damage icon load failed " + ex); }
                icons[name] = sprite;
            }
            if (sprite == null) { if (missingIconLogs.Add(name)) Harmony_Patch.LogWarning("[LobotomyRougeLike] damage icon missing " + name); return; }
            effect.Icon.sprite = sprite; effect.Icon.color = Color.white; effect.IconOut.enabled = false;
        }
    }

    public sealed class RougeDamageMotion : MonoBehaviour
    {
        DamageEffect effect;
        DamagePresentationKind kind;
        Transform visual;
        Vector3 startPosition, expectedScale;
        readonly List<Graphic> graphics = new List<Graphic>();
        readonly List<Color> colors = new List<Color>();
        float elapsed, direction;
        public void Configure(DamageEffect value, DamagePresentationKind presentationKind, Transform visualRoot)
        {
            effect = value; kind = presentationKind; visual = visualRoot; elapsed = 0f; startPosition = transform.position; expectedScale = visual == null ? Vector3.one : visual.localScale;
            direction = UnityEngine.Random.value < .5f ? -1f : 1f;
            graphics.Clear(); colors.Clear();
            AddGraphic(effect.DamageCount); AddGraphic(effect.Icon); AddGraphic(effect.IconOut); AddGraphic(effect.Frame);
            AddGraphic(effect.Fill); AddGraphic(effect.DamageContext); AddGraphic(effect.DefenseTypeText); AddGraphic(effect.DefenseTypeInner);
            if (kind == DamagePresentationKind.Critical) { if (visual != null) visual.localScale = expectedScale * 3f; SetAlpha(0f); }
        }
        void AddGraphic(Graphic graphic) { if (graphic == null || graphics.Contains(graphic)) return; graphics.Add(graphic); colors.Add(graphic.color); }
        void Update()
        {
            if (effect == null) { Destroy(this); return; }
            elapsed += Time.unscaledDeltaTime;
            if (kind == DamagePresentationKind.Additional)
            {
                float p = Mathf.Clamp01(elapsed / 1.6f), curve = p * p;
                transform.position = startPosition + new Vector3(direction * .65f * curve, .55f * curve + .25f * curve * p, 0f);
                SetAlpha(elapsed < 1.2f ? 1f : 1f - Mathf.Clamp01((elapsed - 1.2f) / .4f));
            }
            else
            {
                float appear = Mathf.Clamp01(elapsed / .3f);
                if (visual != null) visual.localScale = expectedScale * Mathf.Lerp(3f, 1f, appear * appear);
                SetAlpha(elapsed < 1.2f ? appear : 1f - Mathf.Clamp01((elapsed - 1.2f) / .4f));
            }
            if (elapsed >= 1.6f) enabled = false; // EffectLayer owns and destroys the effect.
        }
        void SetAlpha(float alpha) { for (int i = 0; i < graphics.Count; i++) { if (graphics[i] == null) continue; var color = colors[i]; color.a *= alpha; graphics[i].color = color; } }
    }
}
