using System.Collections.Generic;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// low-poly частицы для взаимодействий. меши лежат в Resources/FX (SM_FX_*.fbx, сделаны в Blender).
    /// вызов: LowPolyFX.Play(LowPolyFX.Kind.CardboardChips, позиция);
    /// системы частиц создаются кодом при первом вызове и переиспользуются.
    /// </summary>
    public static class LowPolyFX
    {
        public enum Kind
        {
            CardboardChips,   // разрезали скотч ножом: кусочки картона
            TapeBits,         // обрывки скотча
            Dust,             // пыль: коробка упала из трубы, предмет поставили
            Sparkle,          // искры-звёздочки: заклеили коробку, успех
            Ink,              // брызги чернил от штампа
            NfcWaves,         // кольца над NFC-терминалом при оплате
            Notes,            // нотки от звонка
            BellWaves,        // кольца звука от звонка
            Confetti,         // конфетти: наклейка наклеена
            Success,          // зелёная галочка
            Error,            // красный крестик
        }

        class Preset
        {
            public string mesh;
            public int count = 10;
            public Vector2 size = new Vector2(0.01f, 0.02f);
            public Vector2 speed = new Vector2(0.3f, 0.8f);
            public Vector2 life = new Vector2(0.5f, 0.9f);
            public float gravity = 1f;
            public Color colA = Color.white, colB = Color.white;
            public float coneAngle = 35f;
            public float radius = 0.02f;
            public bool faceCamera;        // плоская иконка лицом к камере (звезда, нота, галочка)
            public bool tumble = true;     // случайное вращение в полёте
            public bool grow;              // растёт со временем (кольца, пыль)
            public bool flat;              // лежит на поверхности (чернила)
            public float drag = 1.5f;
        }

        static readonly Dictionary<Kind, Preset> presets = new Dictionary<Kind, Preset>
        {
            { Kind.CardboardChips, new Preset { mesh = "SM_FX_Chip", count = 14, size = new Vector2(0.008f, 0.016f), speed = new Vector2(0.4f, 1.0f),
                colA = new Color(0.72f, 0.5f, 0.3f), colB = new Color(0.55f, 0.36f, 0.2f), coneAngle = 50f } },
            { Kind.TapeBits, new Preset { mesh = "SM_FX_TapeBit", count = 8, size = new Vector2(0.02f, 0.035f), speed = new Vector2(0.3f, 0.7f),
                colA = new Color(0.85f, 0.7f, 0.45f), colB = new Color(0.95f, 0.82f, 0.55f), gravity = 0.6f, coneAngle = 60f } },
            { Kind.Dust, new Preset { mesh = "SM_FX_Puff", count = 9, size = new Vector2(0.03f, 0.07f), speed = new Vector2(0.15f, 0.4f),
                life = new Vector2(0.4f, 0.7f), colA = new Color(0.85f, 0.82f, 0.76f), colB = new Color(0.7f, 0.67f, 0.62f),
                gravity = -0.05f, coneAngle = 80f, radius = 0.1f, grow = true, drag = 4f } },
            { Kind.Sparkle, new Preset { mesh = "SM_FX_Star", count = 8, size = new Vector2(0.015f, 0.03f), speed = new Vector2(0.3f, 0.7f),
                colA = new Color(1f, 0.85f, 0.2f), colB = new Color(1f, 1f, 0.6f), gravity = 0.2f, coneAngle = 45f, faceCamera = true } },
            { Kind.Ink, new Preset { mesh = "SM_FX_Ink", count = 6, size = new Vector2(0.006f, 0.014f), speed = new Vector2(0.1f, 0.35f),
                life = new Vector2(0.35f, 0.6f), colA = new Color(0.15f, 0.2f, 0.65f), colB = new Color(0.25f, 0.1f, 0.5f),
                gravity = 1.5f, coneAngle = 70f, flat = true } },
            { Kind.NfcWaves, new Preset { mesh = "SM_FX_Ring", count = 3, size = new Vector2(0.06f, 0.06f), speed = new Vector2(0.12f, 0.12f),
                life = new Vector2(0.7f, 0.7f), colA = new Color(0.3f, 0.85f, 1f), colB = new Color(0.3f, 0.85f, 1f),
                gravity = 0f, coneAngle = 0f, radius = 0f, tumble = false, grow = true, drag = 0f } },
            { Kind.Notes, new Preset { mesh = "SM_FX_Note", count = 4, size = new Vector2(0.025f, 0.04f), speed = new Vector2(0.15f, 0.3f),
                life = new Vector2(0.9f, 1.3f), colA = new Color(1f, 0.8f, 0.15f), colB = new Color(1f, 0.55f, 0.1f),
                gravity = -0.15f, coneAngle = 30f, faceCamera = true, drag = 1f } },
            { Kind.BellWaves, new Preset { mesh = "SM_FX_Ring", count = 2, size = new Vector2(0.08f, 0.08f), speed = new Vector2(0.05f, 0.05f),
                life = new Vector2(0.6f, 0.6f), colA = new Color(1f, 0.95f, 0.7f), colB = new Color(1f, 0.95f, 0.7f),
                gravity = 0f, coneAngle = 0f, radius = 0f, tumble = false, grow = true, flat = true, drag = 0f } },
            { Kind.Confetti, new Preset { mesh = "SM_FX_Confetti", count = 16, size = new Vector2(0.008f, 0.014f), speed = new Vector2(0.5f, 1.0f),
                colA = new Color(1f, 0.3f, 0.4f), colB = new Color(0.3f, 0.6f, 1f), gravity = 0.5f, coneAngle = 40f, drag = 2.5f } },
            { Kind.Success, new Preset { mesh = "SM_FX_Check", count = 1, size = new Vector2(0.05f, 0.05f), speed = new Vector2(0.15f, 0.15f),
                life = new Vector2(0.8f, 0.8f), colA = new Color(0.25f, 0.85f, 0.3f), colB = new Color(0.25f, 0.85f, 0.3f),
                gravity = 0f, coneAngle = 0f, radius = 0f, faceCamera = true, tumble = false, drag = 1f } },
            { Kind.Error, new Preset { mesh = "SM_FX_Cross", count = 1, size = new Vector2(0.05f, 0.05f), speed = new Vector2(0.1f, 0.1f),
                life = new Vector2(0.8f, 0.8f), colA = new Color(0.9f, 0.2f, 0.15f), colB = new Color(0.9f, 0.2f, 0.15f),
                gravity = 0f, coneAngle = 0f, radius = 0f, faceCamera = true, tumble = false, drag = 1f } },
        };

        static readonly Dictionary<Kind, ParticleSystem> systems = new Dictionary<Kind, ParticleSystem>();
        static Transform root;
        static Material material;

        /// <summary>общий множитель количества частиц (0 - выключить эффекты).</summary>
        public static float amount = 1f;

        /// <summary>выпустить эффект в точке. up - куда «вверх» летят частицы (по умолчанию вверх по миру).</summary>
        public static void Play(Kind kind, Vector3 position, Vector3? up = null, float scale = 1f)
        {
            if (amount <= 0f) return;

            ParticleSystem ps;
            try
            {
                ps = Get(kind);
            }
            catch (System.Exception e)
            {
                // Косметический эффект не должен ронять игровую логику (например, корутину диалога).
                Debug.LogWarning("LowPolyFX: не удалось создать эффект " + kind + ": " + e.Message);
                return;
            }
            if (ps == null) return;
            var p = presets[kind];
            Vector3 dir = (up ?? Vector3.up).normalized;
            if (dir.sqrMagnitude < 1e-4f) dir = Vector3.up;
            ps.transform.SetPositionAndRotation(position, Quaternion.FromToRotation(Vector3.forward, dir));
            var ep = new ParticleSystem.EmitParams { applyShapeToPosition = true };
            int n = Mathf.Max(1, Mathf.RoundToInt(p.count * amount));
            if (kind == Kind.NfcWaves || kind == Kind.BellWaves)
            {
                // кольца по одному с задержкой - «волны»
                for (int i = 0; i < n; i++) Runner.Delay(i * 0.18f, () => { if (ps != null) ps.Emit(ep, 1); });
                return;
            }
            if (scale != 1f)
            {
                for (int i = 0; i < n; i++) { ep.startSize = Random.Range(p.size.x, p.size.y) * scale; ps.Emit(ep, 1); }
                return;
            }
            ps.Emit(ep, n);
        }

        static ParticleSystem Get(Kind kind)
        {
            if (systems.TryGetValue(kind, out var ps) && ps != null) return ps;
            if (root == null)
            {
                var go = new GameObject("LowPolyFX");
                Object.DontDestroyOnLoad(go);
                root = go.transform;
            }
            var p = presets[kind];
            var mesh = LoadMesh(p.mesh);
            if (mesh == null) { Debug.LogWarning("LowPolyFX: нет меша Resources/FX/" + p.mesh); return null; }

            var obj = new GameObject("FX " + kind);
            obj.transform.SetParent(root, false);
            ps = obj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 1f;
            main.maxParticles = 200;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(p.life.x, p.life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(p.speed.x, p.speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(p.size.x, p.size.y);
            main.startColor = new ParticleSystem.MinMaxGradient(p.colA, p.colB);
            main.gravityModifier = p.gravity;
            main.startRotation3D = true;
            if (p.faceCamera || p.flat || !p.tumble)
            {
                // меши лежат в плоскости XZ: повернуть лицом к камере / оставить лежать на поверхности
                main.startRotationX = p.faceCamera ? -Mathf.PI / 2f : 0f;
                main.startRotationY = p.flat ? new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f) : 0f;
                main.startRotationZ = 0f;
            }
            else
            {
                var full = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startRotationX = full; main.startRotationY = full; main.startRotationZ = full;
            }

            var em = ps.emission; em.enabled = false;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = p.coneAngle;
            shape.radius = Mathf.Max(0.0001f, p.radius);
            shape.radiusThickness = 1f;

            if (p.tumble)
            {
                var rot = ps.rotationOverLifetime;
                rot.enabled = true;
                rot.separateAxes = true;
                rot.x = new ParticleSystem.MinMaxCurve(-6f, 6f);
                rot.y = new ParticleSystem.MinMaxCurve(-6f, 6f);
                rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            }
            if (p.drag > 0f)
            {
                var lim = ps.limitVelocityOverLifetime;
                lim.enabled = true;
                lim.limit = 10f;
                lim.drag = p.drag;
            }

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = p.grow
                ? new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(1f, 1.6f)))
                : new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.15f, 1f), new Keyframe(0.75f, 1f), new Keyframe(1f, 0f)));

            if (p.grow)
            {
                var col = ps.colorOverLifetime;
                col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                          new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
            }

            var r = obj.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = mesh;
            r.alignment = p.faceCamera ? ParticleSystemRenderSpace.View : ParticleSystemRenderSpace.World;
            var mat = Material(p.grow);
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;

            systems[kind] = ps;
            return ps;
        }

        static Material materialFade;

        static Material Material(bool transparent)
        {
            ref Material m = ref transparent ? ref materialFade : ref material;
            if (m != null) return m;
            var sh = Shader.Find("Universal Render Pipeline/Particles/Simple Lit")
                     ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                     ?? Shader.Find("Particles/Standard Unlit")
                     ?? Shader.Find("Universal Render Pipeline/Lit")
                     ?? Shader.Find("Standard");
            if (sh == null)
            {
                // В билде шейдеры могут быть вырезаны. Не создаём Material(null) -
                // это исключение раньше убивало корутину диалога с покупателем.
                Debug.LogWarning("LowPolyFX: не найден шейдер частиц (вырезан из билда).");
                return null;
            }
            m = new Material(sh) { name = transparent ? "FX low-poly (fade)" : "FX low-poly" };
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);        // обрывки скотча - одна сторона
            if (transparent && m.HasProperty("_Surface"))
            {
                m.SetFloat("_Surface", 1f);                                 // Transparent
                m.SetFloat("_Blend", 0f);                                   // Alpha
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            return m;
        }

        static Mesh LoadMesh(string name)
        {
            var mesh = Resources.Load<Mesh>("FX/" + name);
            if (mesh != null) return mesh;
            var go = Resources.Load<GameObject>("FX/" + name);
            var mf = go != null ? go.GetComponentInChildren<MeshFilter>() : null;
            return mf != null ? mf.sharedMesh : null;
        }

        /// <summary>маленький помощник для отложенных вызовов (волны колец).</summary>
        class Runner : MonoBehaviour
        {
            static Runner inst;
            public static void Delay(float t, System.Action a)
            {
                if (t <= 0f) { a(); return; }
                if (inst == null)
                {
                    var go = new GameObject("LowPolyFX delays");
                    Object.DontDestroyOnLoad(go);
                    inst = go.AddComponent<Runner>();
                }
                inst.StartCoroutine(Wait(t, a));
            }
            static System.Collections.IEnumerator Wait(float t, System.Action a)
            {
                yield return new WaitForSeconds(t);
                a();
            }
        }
    }
}
