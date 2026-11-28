using System;
using System.Collections.Generic;
using UnityEngine;

namespace PostOffice.Controls
{
    /// <summary>что-то в мире, по чему можно кликнуть (монитор, стеллаж...).</summary>
    public interface IClickable
    {
        /// <summary>можно ли кликнуть сейчас (с учётом предмета в руке).</summary>
        bool CanClick(Draggable held);
        void OnClicked(RaycastHit hit);
    }

    /// <summary>
    /// режим «клик - взял, клик - поставил» (clickToHold):
    ///  • клик по предмету - он у игрока в руке (висит перед камерой и следует за курсором);
    ///  • под курсором синим полупрозрачным силуэтом видно, куда и как ровно он встанет; клик - поставить туда;
    ///  • зажать пкм - поднести предмет к глазам и крутить мышью (найти надпись «Made in»);
    ///  • колёсико - повернуть предмет вокруг вертикали;
    ///  • с ножом/скотчем в руке клик по шву коробки - начать резать/заклеивать;
    ///  • с наклейкой в руке клик по коробке - приклеить.
    /// кнопки, крышки коробок и ставня по-прежнему нажимаются/тянутся лкм.
    /// </summary>
    public partial class DragController
    {
        [Header("режим «клик - взял, клик - поставил»")]
        public bool clickToHold;
        [Tooltip("материал силуэта, куда встанет предмет (прозрачный синий). пусто - создаётся сам")]
        public Material ghostMaterial;
        public Color ghostColor = new Color(0.2f, 0.6f, 1f, 0.35f);
        [Tooltip("на каком расстоянии от камеры висит предмет в руке (м)")]
        public float handDistance = 0.45f;
        [Tooltip("на каком расстоянии рассматривается предмет (зажата пкм)")]
        public float inspectDistance = 0.2f;
        [Tooltip("поверхность считается горизонтальной, если нормаль смотрит вверх хотя бы настолько")]
        [Range(0f, 1f)] public float minSurfaceUp = 0.7f;

        /// <summary>предмет в руке (режим clickToHold).</summary>
        public Draggable Held => held;
        public bool IsHolding => held != null;
        /// <summary>силуэт сейчас показывает допустимое место.</summary>
        public bool PlacementValid => ghostValid;

        /// <summary>перед тем как взять предмет: вернуть true, если клик обработан иначе (например, показали меню).</summary>
        public static Func<Draggable, RaycastHit, bool> BeforePickUp;
        /// <summary>клик с предметом в руке по предмету/месту, который нужно обработать иначе (наклейка по коробке и т.п.). true - обработано.</summary>
        public static Func<Draggable, RaycastHit, bool> HeldClick;
        public event Action<Draggable> Placed;

        Draggable held;
        CameraNavigator navCache;
        Rigidbody heldRb;
        bool heldSavedKinematic;
        float heldYaw;
        Quaternion inspectRot = Quaternion.identity;
        bool inspecting;
        Bounds heldLocal;           // габариты предмета в его локальных координатах (без поворота)
        Vector3 pickPos;
        Quaternion pickRot;
        readonly List<Collider> heldColliders = new List<Collider>();
        readonly List<Rigidbody> carried = new List<Rigidbody>();
        readonly Dictionary<Rigidbody, bool> carriedKinematic = new Dictionary<Rigidbody, bool>();
        readonly Dictionary<Rigidbody, Transform> carriedParent = new Dictionary<Rigidbody, Transform>();
        readonly Dictionary<Rigidbody, Collider[]> carriedColliders = new Dictionary<Rigidbody, Collider[]>();
        readonly Dictionary<Rigidbody, bool[]> carriedColliderStates = new Dictionary<Rigidbody, bool[]>();
        TapedBox carriedBox;
        TapedBox pickedContentOwner;
        GameObject ghost;
        bool ghostValid;
        Vector3 ghostPos;
        Quaternion ghostRot;

        // ---------- кадр ----------

        /// <summary>для автотестов: подменить позицию курсора и «нажать» лкм.</summary>
        public static Vector2? DebugPointer;
        public static bool DebugClick;
        static Vector2 PointerPos => DebugPointer ?? MouseInput.Position;
        static bool ClickPressed
        {
            get { if (DebugClick) { DebugClick = false; return true; } return MouseInput.LeftPressedThisFrame; }
        }

        void UpdateHold()
        {
            Ray ray = cam.ScreenPointToRay(PointerPos);
            bool overUI = DebugPointer == null && PointerOverUI();

            // кнопки, крышки, ставня - как раньше: держишь лкм - тянешь.
            if (Current != null)
            {
                SetHoverTarget(null);
                if (!Current.isActiveAndEnabled || (Current.CustomDrag == null && !Current.canBeDragged) || !MouseInput.LeftHeld) Release();
                else if (Current.CustomDrag != null) Current.CustomDrag.UpdateCustomDrag(ray);
                else
                {
                    // обычное перетаскивание с физикой (на рабочем столе)
                    HandleRotation();
                    HandleScrollDistance();
                    if (!IsRotating) { if (freezeTargetFrames > 0) freezeTargetFrames--; else UpdateTarget(); }
                }
                return;
            }

            if (held != null)
            {
                if (!held.isActiveAndEnabled || heldRb == null) { held = null; heldRb = null; HideGhost(); return; }
                if (navCache == null) navCache = FindAnyObjectByType<CameraNavigator>();
                // ушли к другой точке обзора с инструментом стола - он возвращается на место
                if (navCache != null && navCache.IsMoving && !navCache.IsOverridden && held.GetComponent<AreaLimit>() != null) { CancelHold(); return; }
                SetHovered(null);
                SetHoverTarget(null);
                HoverText?.Invoke(null);

                inspecting = MouseInput.RightHeld;
                if (inspecting)
                {
                    Vector2 d = MouseInput.Delta * rotateSensitivity;
                    Transform ct = cam.transform;
                    inspectRot = Quaternion.AngleAxis(-d.x, ct.up) * Quaternion.AngleAxis(d.y, ct.right) * inspectRot;
                }
                else inspectRot = Quaternion.Slerp(inspectRot, Quaternion.identity, 1f - Mathf.Exp(-10f * Time.deltaTime));

                float s = MouseInput.ScrollSteps;
                if (s != 0f) heldYaw += s * 15f;

                if (!inspecting && !overUI) UpdateGhost(ray); else HideGhost();
                MoveHeld(ray);

                // Содержимое коробки не выпадает при наклоне/переносе:
                // оно остаётся внутри до ручного извлечения игроком.

                if (ClickPressed && !overUI && !inspecting) ClickWhileHolding(ray);
                return;
            }

            RaycastHit hit = default;
            Draggable under = overUI ? null : RaycastDraggable(out hit);
            SetHovered(under);
            IClickable hoverClick = null;
            RaycastHit wh = default;
            if (under == null && !overUI && Physics.Raycast(ray, out wh, maxPickDistance, pickMask, QueryTriggerInteraction.Ignore))
            {
                hoverClick = wh.collider.GetComponentInParent<IClickable>();
                if (hoverClick != null && !hoverClick.CanClick(null)) hoverClick = null;
            }
            SetHoverTarget(hoverClick as Component);
            HoverText?.Invoke(under != null ? NameOf(under) : (hoverClick is IHoverTarget ht ? ht.HoverName : null));
            if (!ClickPressed || overUI) return;

            if (under != null)
            {
                if (under.CustomDrag != null || under.Body == null || (UsePhysicsDrag != null && UsePhysicsDrag(under))) { BeginDrag(under, hit); return; }
                if (BeforePickUp != null && BeforePickUp(under, hit)) return;
                PickUp(under);
                return;
            }

            // клик по миру: монитор, стеллаж, покупатель...
            if (hoverClick != null) { SetHoverTarget(null); hoverClick.OnClicked(wh); }
        }

        // ---------- взять ----------

        /// <summary>взять предмет в руку (режим clickToHold).</summary>
        public void PickUp(Draggable d)
        {
            if (d == null || d.Body == null) return;
            if (held != null) CancelHold();
            pickedContentOwner = null;
            var parentBox = d.transform.parent != null ? d.transform.parent.GetComponentInParent<TapedBox>() : null;
            if (parentBox != null && parentBox.CurrentContents().Contains(d.gameObject))
                pickedContentOwner = parentBox;
            held = d;
            heldRb = d.Body;
            pickPos = heldRb.position;
            pickRot = heldRb.rotation;
            heldSavedKinematic = heldRb.isKinematic;
            if (pickedContentOwner != null)
            {
                pickedContentOwner.ForgetContent(d.gameObject);
                d.transform.SetParent(null, true);
                heldSavedKinematic = false;
            }

            // что лежит в открытой коробке - едет вместе с ней
            carried.Clear();
            carriedKinematic.Clear();
            carriedParent.Clear();
            carriedColliders.Clear();
            carriedColliderStates.Clear();
            carriedBox = d.GetComponent<TapedBox>();
            if (carriedBox != null) carriedBox.SnapContentsIntoBox();
            if (carriedBox != null)
                foreach (var r in carriedBox.ContentsForCarry())
                {
                    if (r == null) continue;
                    carried.Add(r);
                    carriedKinematic[r] = r.isKinematic;
                    carriedParent[r] = r.transform.parent;

                    var cols = r.GetComponentsInChildren<Collider>(true);
                    var states = new bool[cols.Length];
                    for (int i = 0; i < cols.Length; i++)
                    {
                        states[i] = cols[i].enabled;
                        cols[i].enabled = false;
                    }
                    carriedColliders[r] = cols;
                    carriedColliderStates[r] = states;

                    r.isKinematic = true;
                    r.interpolation = RigidbodyInterpolation.None;
                    r.transform.SetParent(d.transform, true);
                }

            heldLocal = LocalBoundsOf(d);
            heldRb.isKinematic = true;
            heldRb.interpolation = RigidbodyInterpolation.None;

            heldColliders.Clear();
            foreach (var c in d.GetComponentsInChildren<Collider>())
                if (c.enabled) { heldColliders.Add(c); c.enabled = false; }

            // из всех зон (весы, прилавок) предмет уходит сразу
            foreach (var z in new List<DropZone>(d.Zones)) if (z != null) { z.ForceRemove(d); d.ExitZone(z); }

            heldYaw = d.keepUpright ? heldRb.rotation.eulerAngles.y : 0f;
            pickYaw = heldYaw;
            inspectRot = Quaternion.identity;
            BuildGhost(d);
            d.NotifyPickedUp();
            PickedUp?.Invoke(d);
        }

        Bounds LocalBoundsOf(Draggable d)
        {
            bool has = false;
            Bounds b = new Bounds();
            Transform t = d.transform;
            foreach (var c in d.GetComponentsInChildren<Collider>())
            {
                if (!c.enabled || c.isTrigger) continue;
                if (c.attachedRigidbody != null && c.attachedRigidbody != d.Body) continue;
                Bounds wb = LocalColliderBox(c, out Matrix4x4 m);
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = wb.center + Vector3.Scale(wb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = t.InverseTransformPoint(m.MultiplyPoint3x4(corner));
                    if (!has) { b = new Bounds(p, Vector3.zero); has = true; } else b.Encapsulate(p);
                }
            }
            if (!has) b = new Bounds(Vector3.zero, Vector3.one * 0.05f);
            return b;
        }

        /// <summary>коробка коллайдера в его собственных координатах (+ матрица в мир).</summary>
        static Bounds LocalColliderBox(Collider c, out Matrix4x4 toWorld)
        {
            toWorld = c.transform.localToWorldMatrix;
            switch (c)
            {
                case BoxCollider bc: return new Bounds(bc.center, bc.size);
                case SphereCollider sc: return new Bounds(sc.center, Vector3.one * sc.radius * 2f);
                case CapsuleCollider cc:
                    Vector3 s = Vector3.one * cc.radius * 2f; s[cc.direction] = cc.height;
                    return new Bounds(cc.center, s);
                case MeshCollider mc when mc.sharedMesh != null: return mc.sharedMesh.bounds;
            }
            toWorld = Matrix4x4.identity;
            return c.bounds;
        }

        // ---------- в руке ----------

        Quaternion UprightRotation => Quaternion.Euler(0f, heldYaw, 0f);

        void MoveHeld(Ray ray)
        {
            Quaternion rot = held.keepUpright ? UprightRotation : pickRot;
            if (!inspecting && held.overrideHeldRotation) rot = Quaternion.Euler(held.heldEuler);
            float dist = handDistance;
            Vector3 center;
            if (inspecting)
            {
                // к глазам, в центр экрана
                Transform ct = cam.transform;
                float size = heldLocal.extents.magnitude;
                dist = Mathf.Max(inspectDistance, size * 2.2f + cam.nearClipPlane);
                center = ct.position + ct.forward * dist;
                rot = inspectRot * UprightRotation;
            }
            else
            {
                // в руке - внизу слева, курсор и синий силуэт остаются свободными
                dist = Mathf.Max(handDistance, heldLocal.extents.magnitude * 2.2f + cam.nearClipPlane + 0.05f);
                center = cam.ViewportPointToRay(handViewport).GetPoint(dist);
                rot = Quaternion.Euler(0f, cam.transform.eulerAngles.y + 20f, 0f) * Quaternion.Euler(0f, heldYaw - pickYaw, 0f);
            }
            Vector3 pos = center - rot * heldLocal.center;
            float k = 1f - Mathf.Exp(-25f * Time.deltaTime);
            Vector3 p = Vector3.Lerp(held.transform.position, pos, k);
            Quaternion r = Quaternion.Slerp(held.transform.rotation, rot, k);
            held.transform.SetPositionAndRotation(p, r);
            heldRb.position = p;
            heldRb.rotation = r;
        }

        void ClickWhileHolding(Ray ray)
        {
            // особые случаи: инструмент по шву, наклейка по коробке
            if (RaycastIgnoringHeld(ray, out RaycastHit hit))
            {
                var under = hit.collider.GetComponentInParent<Draggable>();
                while (under != null && under.partOf != null && under.partOf != under) under = under.partOf;

                var tool = held.GetComponent<RailTool>();
                var box = under != null ? under.GetComponent<TapedBox>() : null;
                if (tool != null && box != null)
                {
                    var t = held;
                    Vector3 p0 = pickPos; Quaternion r0 = pickRot;
                    RestoreHeld(t.transform.position, t.transform.rotation, false);
                    if (box.TryUseTool(tool)) return;
                    PickUp(t); // не получилось (коробка уже вскрыта / крышки открыты) - остаётся в руке
                    pickPos = p0; pickRot = r0;
                    if (GameHint != null) GameHint(tool is StationeryKnife
                        ? "Нож - по скотчу заклеенной коробки. Коробка должна стоять ровно."
                        : "Скотч - по шву коробки с закрытыми крышками (крышки закрываются кликом).");
                    return;
                }
                if (HeldClick != null && HeldClick(held, hit)) return;

                var clickable = hit.collider.GetComponentInParent<IClickable>();
                if (!ghostValid && clickable != null && clickable.CanClick(held)) { clickable.OnClicked(hit); return; }
            }

            if (ghostValid) Place(ghostPos, ghostRot);
        }

        /// <summary>подсказка игроку (показывает игра).</summary>
        public static Action<string> GameHint;

        // ---------- поставить / вернуть ----------

        void Place(Vector3 pos, Quaternion rot)
        {
            var d = held;
            bool intoBox = ghostIntoBox;
            RestoreHeld(pos, rot, true);
            Placed?.Invoke(d);
            if (intoBox && GameHint != null) GameHint("Положено в коробку");
        }

        /// <summary>вернуть предмет туда, откуда взяли (например, ушли от стола с инструментом в руке).</summary>
        public void CancelHold()
        {
            if (held == null) return;
            RestoreHeld(pickPos, pickRot, true);
        }

        void SpillCarried()
        {
            var spilled = new List<Rigidbody>(carried);
            foreach (var r in spilled)
            {
                if (r == null) continue;
                r.transform.SetParent(carriedParent.TryGetValue(r, out var p) ? p : null, true);
                r.isKinematic = carriedKinematic.TryGetValue(r, out bool k) && k;
                r.interpolation = r.isKinematic ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
                if (carriedColliders.TryGetValue(r, out var cols) && cols != null &&
                    carriedColliderStates.TryGetValue(r, out var states))
                    for (int i = 0; i < cols.Length; i++)
                        if (cols[i] != null) cols[i].enabled = states[i];
                if (!r.isKinematic)
                {
                    SetVelocity(r, heldRb != null ? heldRb.GetPointVelocity(r.worldCenterOfMass) : Vector3.zero);
                    r.angularVelocity = Vector3.zero;
                    r.WakeUp();
                }
            }
            carried.Clear();
            carriedKinematic.Clear();
            carriedParent.Clear();
            carriedColliders.Clear();
            carriedColliderStates.Clear();
            if (carriedBox != null) carriedBox.ForgetContents(spilled);
            carriedBox = null;
        }

        void RestoreHeld(Vector3 pos, Quaternion rot, bool notify)
        {
            SetHeldVisible(true);
            var d = held;
            var releasedContentOwner = pickedContentOwner;
            pickedContentOwner = null;
            held = null;
            HideGhost();
            if (d == null || heldRb == null) { heldRb = null; return; }

            d.transform.SetPositionAndRotation(pos, rot);
            heldRb.position = pos;
            heldRb.rotation = rot;
            foreach (var c in heldColliders) if (c != null) c.enabled = true;
            heldColliders.Clear();
            heldRb.interpolation = RigidbodyInterpolation.Interpolate;
            heldRb.isKinematic = heldSavedKinematic;
            if (!heldRb.isKinematic) { SetVelocity(heldRb, Vector3.zero); heldRb.angularVelocity = Vector3.zero; heldRb.WakeUp(); }
            var releasedBox = d.GetComponent<TapedBox>();
            if (releasedBox != null) releasedBox.AlignUpright();

            foreach (var r in carried)
            {
                if (r == null) continue;
                r.transform.SetParent(carriedParent.TryGetValue(r, out var p) ? p : null, true);
                r.isKinematic = carriedKinematic.TryGetValue(r, out bool k) && k;
                r.interpolation = r.isKinematic ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
                if (carriedColliders.TryGetValue(r, out var cols) && cols != null &&
                    carriedColliderStates.TryGetValue(r, out var states))
                    for (int i = 0; i < cols.Length; i++)
                        if (cols[i] != null) cols[i].enabled = states[i];
                if (!r.isKinematic) { SetVelocity(r, Vector3.zero); r.angularVelocity = Vector3.zero; }
            }
            carried.Clear();
            carriedKinematic.Clear();
            carriedParent.Clear();
            carriedColliders.Clear();
            carriedColliderStates.Clear();
            carriedBox = null;

            // Если достали предмет из открытой коробки:
            // рядом с коробкой возвращаем его внутрь, иначе оставляем снаружи.
            if (releasedContentOwner != null)
            {
                var rb = d.GetComponent<Rigidbody>();
                if (releasedContentOwner.IsCut && IsInsideBox(releasedContentOwner, d.transform.position))
                {
                    // Сохраняем точку, куда игрок положил предмет, а не
                    // отправляем его в фиксированный слот.
                    releasedContentOwner.PutInsideAt(d.gameObject, d.transform.position, d.transform.rotation);
                }
                else
                {
                    d.transform.SetParent(null, true);
                    if (rb != null)
                    {
                        rb.isKinematic = false;
                        rb.useGravity = true;
                        rb.WakeUp();
                    }
                }
            }

            heldRb = null;
            Physics.SyncTransforms();
            if (notify) { d.NotifyDropped(); Dropped?.Invoke(d); }
            else d.NotifyDropped();
        }

        static bool IsInsideBox(TapedBox box, Vector3 world)
        {
            if (box == null) return false;
            Vector3 lp = box.transform.InverseTransformPoint(world);
            Vector3 d = lp - box.interiorCenter;
            Vector3 h = box.interiorSize * 0.5f;
            const float margin = 0.05f;
            return Mathf.Abs(d.x) <= h.x + margin &&
                   Mathf.Abs(d.y) <= h.y + margin &&
                   Mathf.Abs(d.z) <= h.z + margin;
        }

        // ---------- силуэт: куда встанет ----------

        bool RaycastIgnoringHeld(Ray ray, out RaycastHit best)
        {
            best = default;
            int n = Physics.RaycastNonAlloc(ray, hits, maxPickDistance, surfaceMask, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (IsHeldPart(h.collider)) continue;
                if (h.distance < bestDist) { bestDist = h.distance; best = h; found = true; }
            }
            return found;
        }

        bool IsHeldPart(Collider c)
        {
            if (c == null || held == null) return false;
            if (c.transform.IsChildOf(held.transform)) return true;
            var r = c.attachedRigidbody;
            return r != null && (r == heldRb || carried.Contains(r));
        }

        readonly Collider[] overlapBuf = new Collider[32];

        void UpdateGhost(Ray ray)
        {
            ghostValid = false;
            ghostIntoBox = false;
            if (!held.keepUpright || !RaycastIgnoringHeld(ray, out RaycastHit hit) ||
                (hit.normal.y < minSurfaceUp && !IsOpenBox(hit.collider)))
            {
                HideGhost();
                return;
            }

            // поворот - как в руке, но ровно; на мебели - по её сторонам (кратно 90°)
            float yaw = heldYaw;
            if (hit.collider.attachedRigidbody == null)
            {
                float baseYaw = hit.collider.transform.eulerAngles.y;
                yaw = baseYaw + Mathf.Round((heldYaw - baseYaw) / 90f) * 90f;
            }
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);

            // над открытой коробкой - кладём на дно (а не на край стенки)
            var openBox = hit.collider.GetComponentInParent<TapedBox>();
            if (openBox != null && openBox.IsCut && !IsHeldPart(hit.collider))
            {
                Transform bt = openBox.transform;
                Vector3 lp = bt.InverseTransformPoint(hit.point);
                Vector3 h = openBox.interiorSize * 0.5f, c = openBox.interiorCenter;
                Vector3 ext = new Vector3(heldLocal.extents.x / Mathf.Max(1e-4f, bt.lossyScale.x), 0f, heldLocal.extents.z / Mathf.Max(1e-4f, bt.lossyScale.z));
                float m = Mathf.Max(ext.x, ext.z);
                lp.x = Mathf.Clamp(lp.x, c.x - Mathf.Max(0f, h.x - m), c.x + Mathf.Max(0f, h.x - m));
                lp.z = Mathf.Clamp(lp.z, c.z - Mathf.Max(0f, h.z - m), c.z + Mathf.Max(0f, h.z - m));
                lp.y = c.y - h.y;
                float boxYaw = bt.eulerAngles.y;
                rot = Quaternion.Euler(0f, boxYaw + Mathf.Round((heldYaw - boxYaw) / 90f) * 90f, 0f);
                if (TryPoseAt(bt.TransformPoint(lp), rot, hit.collider, out Vector3 inPos))
                {
                    ShowGhostAt(inPos, rot);
                    ghostIntoBox = true;
                    return;
                }
            }

            if (TryPoseAt(hit.point, rot, hit.collider, out Vector3 pos) || SearchNearby(hit, rot, out pos))
            {
                ghostValid = true;
                ghostPos = pos;
                ghostRot = rot;
                if (ghost != null)
                {
                    ghost.SetActive(true);
                    ghost.transform.SetPositionAndRotation(pos, rot);
                }
            }
            else HideGhost();
        }

        bool IsOpenBox(Collider c)
        {
            var b = c != null ? c.GetComponentInParent<TapedBox>() : null;
            return b != null && b.IsCut && !IsHeldPart(c);
        }

        bool ghostIntoBox;

        void ShowGhostAt(Vector3 pos, Quaternion rot)
        {
            ghostIntoBox = false;
            ghostValid = true;
            ghostPos = pos;
            ghostRot = rot;
            if (ghost != null) { ghost.SetActive(true); ghost.transform.SetPositionAndRotation(pos, rot); }
        }

        bool TryPoseAt(Vector3 point, Quaternion rot, Collider surface, out Vector3 pos)
        {
            Vector3 bottom = new Vector3(heldLocal.center.x, heldLocal.min.y, heldLocal.center.z);
            pos = point - rot * bottom + Vector3.up * 0.002f;

            var limit = held.GetComponent<AreaLimit>();
            if (limit != null && !limit.Contains(pos + rot * heldLocal.center)) return false;

            Vector3 half = heldLocal.extents - Vector3.one * 0.003f;
            half = Vector3.Max(half, Vector3.one * 0.001f);
            Vector3 c = pos + rot * heldLocal.center + Vector3.up * 0.003f;
            int n = Physics.OverlapBoxNonAlloc(c, half, overlapBuf, rot, surfaceMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (IsHeldPart(overlapBuf[i])) continue;
                return false;
            }
            return true;
        }

        /// <summary>под курсором занято - ищем ближайшее свободное место на той же поверхности.</summary>
        bool SearchNearby(RaycastHit hit, Quaternion rot, out Vector3 pos)
        {
            pos = default;
            float step = Mathf.Max(0.02f, Mathf.Min(heldLocal.size.x, heldLocal.size.z) * 0.5f);
            for (int ring = 1; ring <= 5; ring++)
            {
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI / 4f;
                    Vector3 off = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (step * ring);
                    Vector3 from = hit.point + off + Vector3.up * 0.25f;
                    if (!Physics.Raycast(from, Vector3.down, out RaycastHit h2, 0.5f, surfaceMask, QueryTriggerInteraction.Ignore)) continue;
                    if (h2.collider != hit.collider || h2.normal.y < minSurfaceUp) continue;
                    if (TryPoseAt(h2.point, rot, h2.collider, out pos)) return true;
                }
            }
            return false;
        }

        void BuildGhost(Draggable d)
        {
            HideGhost();
            if (ghost != null) Destroy(ghost);
            if (ghostMaterial == null) ghostMaterial = MakeGhostMaterial(ghostColor);
            if (ghostMaterial == null) return;

            ghost = new GameObject("Куда поставить");
            // Силуэт должен повторять реальный масштаб предмета: компоненты
            // уменьшены через localScale, и без этого обводка оставалась старого размера.
            ghost.transform.localScale = d.transform.lossyScale;
            foreach (var mf in d.GetComponentsInChildren<MeshFilter>())
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || !mr.enabled || mf.sharedMesh == null) continue;
                var rb = mf.GetComponentInParent<Rigidbody>();
                if (rb != null && rb != d.Body) continue; // содержимое коробки - не рисуем
                var g = new GameObject(mf.name);
                g.transform.SetParent(ghost.transform, false);
                // поза относительно корня предмета (без его текущего поворота)
                g.transform.localPosition = d.transform.InverseTransformPoint(mf.transform.position);
                g.transform.localRotation = Quaternion.Inverse(d.transform.rotation) * mf.transform.rotation;
                Vector3 ls = mf.transform.lossyScale, ps = d.transform.lossyScale;
                g.transform.localScale = new Vector3(ls.x / ps.x, ls.y / ps.y, ls.z / ps.z);
                g.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var r = g.AddComponent<MeshRenderer>();
                var mats = new Material[mf.GetComponent<MeshRenderer>().sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = ghostMaterial;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            ghost.SetActive(false);
        }

        readonly List<Renderer> hiddenRenderers = new List<Renderer>();
        bool heldHidden;

        /// <summary>пока виден силуэт, сам предмет в руке не рисуем - он не загораживает место.</summary>
        void SetHeldVisible(bool visible)
        {
            if (held == null || heldHidden == !visible) return;
            heldHidden = !visible;
            if (!visible)
            {
                hiddenRenderers.Clear();
                foreach (var r in held.GetComponentsInChildren<Renderer>()) if (r.enabled) { hiddenRenderers.Add(r); r.enabled = false; }
            }
            else
            {
                foreach (var r in hiddenRenderers) if (r != null) r.enabled = true;
                hiddenRenderers.Clear();
            }
        }

        void HideGhost()
        {
            ghostValid = false;
            if (ghost != null) ghost.SetActive(false);
        }

        static Material MakeGhostMaterial(Color c)
        {
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) sh = Shader.Find("Unlit/Color");
            if (sh == null)
            {
                Debug.LogWarning("DragController: шейдер силуэта не найден в билде.");
                return null;
            }
            var m = new Material(sh);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            m.SetColor("_BaseColor", c);
            m.SetColor("_Color", c);
            return m;
        }
    }
}

namespace PostOffice.Controls
{
    public partial class DragController
    {
        /// <summary>клик внутрь открытой коробки (дно, внутренняя сторона стенки, край) берёт товар, а не коробку.</summary>
        Draggable PreferItemInside(Draggable d, RaycastHit hit, Ray ray)
        {
            var box = d.GetComponent<TapedBox>();
            if (box == null || !box.IsCut || hit.collider == null) return d;
            // точка клика над внутренним объёмом коробки (дно, край стенки изнутри, крышка над проёмом) - берём товар
            Vector3 lp = box.transform.InverseTransformPoint(hit.point) - box.interiorCenter;
            Vector3 h = box.interiorSize * 0.5f;
            bool inside = Mathf.Abs(lp.x) <= h.x + 0.004f && Mathf.Abs(lp.z) <= h.z + 0.004f;
            if (!inside) return d;

            Draggable best = null;
            float bestDist = float.MaxValue;
            foreach (var r in box.LooseItemsInside())
            {
                var item = r.GetComponent<Draggable>();
                if (item == null || !item.canBeDragged) continue;
                Vector3 c = r.worldCenterOfMass;
                float dist = Vector3.Cross(ray.direction, c - ray.origin).magnitude; // расстояние от луча
                if (dist < bestDist) { bestDist = dist; best = item; }
            }
            return best != null ? best : d;
        }
    }
}

namespace PostOffice.Controls
{
    /// <summary>объект, по которому можно кликнуть, подсвечивается при наведении и показывает подпись.</summary>
    public interface IHoverTarget
    {
        string HoverName { get; }
        /// <summary>что подсвечивать (null - сам объект).</summary>
        Transform HighlightRoot { get; }
    }

    public partial class DragController
    {
        /// <summary>брать предмет обычным перетаскиванием с физикой (зажатая лкм), а не в руку. например, на рабочем столе.</summary>
        public static Func<Draggable, bool> UsePhysicsDrag;
        /// <summary>подпись объекта под курсором (null - ничего).</summary>
        public static Action<string> HoverText;

        [Tooltip("где на экране держится предмет в руке (0..1 от левого нижнего угла)")]
        public Vector2 handViewport = new Vector2(0.15f, 0.2f);
        float pickYaw;

        Component hoverTarget;
        readonly List<Renderer> hoverRenderers = new List<Renderer>();
        MaterialPropertyBlock hoverMpb;
        static readonly int BaseColorId2 = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId2 = Shader.PropertyToID("_Color");

        void SetHoverTarget(Component c)
        {
            if (c == hoverTarget) return;
            foreach (var r in hoverRenderers) if (r != null) r.SetPropertyBlock(null);
            hoverRenderers.Clear();
            hoverTarget = c;
            if (c == null) return;
            Transform root = c is IHoverTarget ht && ht.HighlightRoot != null ? ht.HighlightRoot : c.transform;
            if (hoverMpb == null) hoverMpb = new MaterialPropertyBlock();
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || r.GetComponent<TMPro.TMP_Text>() != null) continue;
                var mat = r.sharedMaterial;
                Color baseColor = Color.white;
                if (mat != null && mat.HasProperty(BaseColorId2)) baseColor = mat.GetColor(BaseColorId2);
                Color tinted = Color.Lerp(baseColor, new Color(1f, 0.85f, 0.4f), 0.35f);
                r.GetPropertyBlock(hoverMpb);
                hoverMpb.SetColor(BaseColorId2, tinted);
                hoverMpb.SetColor(ColorId2, tinted);
                r.SetPropertyBlock(hoverMpb);
                hoverRenderers.Add(r);
            }
        }

        static string NameOf(Draggable d)
        {
            if (d == null) return null;
            var hn = d.GetComponent<HoverName>();
            if (hn != null && !string.IsNullOrEmpty(hn.text)) return hn.text;
            var info = d.GetComponent<PostOffice.Game.ItemInfo>();
            if (info != null) return info.displayName;
            var parcel = d.GetComponent<PostOffice.Game.Parcel>();
            if (parcel != null)
            {
                string n = parcel.Label != null && !string.IsNullOrEmpty(parcel.Label.code) ? "Посылка " + parcel.Label.code : "Коробка";
                if (!parcel.Box.IsCut) return n + " (заклеена)";
                var inside = new List<string>();
                foreach (var r in parcel.Box.LooseItemsInside()) { var ii = r.GetComponent<PostOffice.Game.ItemInfo>(); if (ii != null) inside.Add(ii.displayName.ToLowerInvariant()); }
                return n + (inside.Count > 0 ? " - внутри: " + string.Join(", ", inside) : " - пустая");
            }
            if (d.GetComponent<PostOffice.Game.Sticker>() != null) return "Наклейка";
            if (d.GetComponent<StationeryKnife>() != null) return "Канцелярский нож";
            if (d.GetComponent<TapeRoll>() != null) return "Скотч";
            if (d.partOf != null) return NameOf(d.partOf);
            return null;
        }
    }
}
