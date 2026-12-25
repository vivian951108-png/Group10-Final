namespace FpsHorrorKit
{
    using System.Collections;
    using System.Collections.Generic;
    using TMPro;
    using UnityEngine;

    /// <summary>
    /// Builds the extra story content when the game starts (nothing has to be saved in the scene):
    /// the locked room on 1F (the owner's last room), more notes, writing on the walls,
    /// the figure at the end of the 2F corridor, footsteps, knocking in the breaker box,
    /// and the breaker key that is needed to turn the power back on.
    /// </summary>
    public static class StoryContent
    {
        // The locked room behind Single_Door_1 (1F): x -5.5 .. -1.5, z -16 .. -10
        private static readonly Vector3 LockedRoomCenter = new Vector3(-3.5f, 0f, -13.1f);
        private const string LockedRoomDoorPath = "Environment/Doors/Single_Door_1";
        private const string BreakerName = "Toggle_Switch_Main";

        public static bool HasBreakerKey { get; private set; }
        public static bool FirstKeyTaken { get; private set; }
        public static bool LanternTaken { get; private set; }

        private static Item breakerKey;
        private static StoryRunner runner;
        private static Material paperMat, woodMat, waxMat, pillMat, clothMat;
        private static readonly List<Light> candles = new List<Light>();

        public static void Build()
        {
            // Static values survive between plays when domain reload is off: reset them
            HasBreakerKey = false;
            FirstKeyTaken = false;
            LanternTaken = false;
            candles.Clear();
            breakerKey = null;

            runner = new GameObject("StoryRunner").AddComponent<StoryRunner>();
            MakeMaterials();
            BuildLockedRoom();
            PlaceNotes();
            CreateBreakerKeyItem();
        }

        // ---------- Events from the rest of the game ----------

        public static void OnFirstKeyTaken()
        {
            FirstKeyTaken = true;
            PuzzleGameManager.SetObjective(LanternTaken ? StoryText.ObjGoStudy : StoryText.ObjFindLight);
            if (runner != null) runner.ArmWatcher();
        }

        public static void OnLanternTaken()
        {
            LanternTaken = true;
            if (FirstKeyTaken) PuzzleGameManager.SetObjective(StoryText.ObjGoStudy);
        }

        public static void OnSafeBlackout()
        {
            PuzzleGameManager.SetObjective(StoryText.ObjLightLantern);
            if (runner != null) runner.StartCoroutine(runner.BlackoutScares());
        }

        /// <summary>The lantern was lit after the blackout: lead the player to the locked room.</summary>
        public static void OnLanternLitAfterBlackout()
        {
            PuzzleGameManager.SetObjective(StoryText.ObjOpenLockedRoom);
            Vector3 door = LockedRoomDoorFront();
            PuzzleGameManager.Instance?.StartGuidance("前往一樓上鎖的房間", door, 1, () =>
                Vector3.Distance(PlayerFeet(), door) < 1.6f || InLockedRoom(PlayerFeet()));
        }

        public static void OnPowerRestored()
        {
            PuzzleGameManager.SetObjective(StoryText.ObjExit);
            if (runner != null) runner.StartCoroutine(runner.ThankYou());
        }

        // ---------- Materials ----------

        private static void MakeMaterials()
        {
            paperMat = Lit(new Color(0.78f, 0.74f, 0.64f), 0.1f);
            woodMat = Lit(new Color(0.16f, 0.1f, 0.06f), 0.35f);
            waxMat = Lit(new Color(0.85f, 0.82f, 0.74f), 0.3f);
            pillMat = Lit(new Color(0.92f, 0.92f, 0.9f), 0.5f);
            clothMat = Lit(new Color(0.03f, 0.03f, 0.035f), 0.05f);
        }

        private static Material Lit(Color color, float smooth)
        {
            Shader shader = Shader.Find("HDRP/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var m = new Material(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            return m;
        }

        private static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, Quaternion rot, bool collider = false)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            if (!collider) Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        // ---------- The locked room ----------

        private static void BuildLockedRoom()
        {
            var root = new GameObject("Story_LockedRoom").transform;
            float floorY = FloorHeight(LockedRoomCenter, 0f);
            Vector3 c = new Vector3(LockedRoomCenter.x, floorY, LockedRoomCenter.z);
            Vector3 doorPos = DoorPosition();

            // The chair in the middle, facing the east wall
            Quaternion facing = Quaternion.LookRotation(Vector3.right, Vector3.up);
            Vector3 chairPos = c + new Vector3(0.3f, 0f, 0f);
            BuildChair(root, chairPos, facing);

            // The last diary lies on the seat
            var journal = Box("Note_FinalJournal", root, chairPos + Vector3.up * 0.485f, new Vector3(0.17f, 0.012f, 0.23f), paperMat,
                Quaternion.Euler(0f, 100f, 0f), true);
            var note = journal.AddComponent<ReadableNote>();
            note.Setup(StoryText.FinalJournalTitle, StoryText.FinalJournalBody, "按 [E] 閱讀日記");
            note.onFirstRead = OnFinalJournalRead;
            ItemGlint.Add(journal.transform);

            // Candles on the floor around the chair
            Vector3[] candleOffsets = { new Vector3(-0.7f, 0, 0.6f), new Vector3(-0.6f, 0, -0.7f), new Vector3(0.9f, 0, 0.8f), new Vector3(1.1f, 0, -0.5f) };
            foreach (Vector3 off in candleOffsets) BuildCandle(root, c + off);

            // Pills and pill boxes thrown all over the floor
            var rng = new System.Random(7);
            for (int i = 0; i < 26; i++)
            {
                Vector3 p = c + new Vector3((float)rng.NextDouble() * 3.2f - 1.6f, 0.01f, (float)rng.NextDouble() * 4.6f - 2.3f);
                float s = i % 4 == 0 ? 0.06f : 0.012f;
                Box("Pill", root, p + Vector3.up * s * 0.5f, i % 4 == 0 ? new Vector3(0.08f, 0.03f, 0.05f) : Vector3.one * s, pillMat,
                    Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
            }

            // Papers and writing all over the walls
            Vector3 eye = c + Vector3.up * 1.4f;
            foreach (Vector3 dir in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                if (!Physics.Raycast(eye, dir, out RaycastHit hit, 4f, ~0, QueryTriggerInteraction.Ignore)) continue;
                DressWall(root, hit.point, hit.normal, floorY, doorPos, rng, dir == Vector3.right);
            }

            // Walking in shows what this room is
            AreaHint.Create("LockedRoom", c + Vector3.up * 1.2f, new Vector3(3.4f, 2.4f, 5.2f), StoryText.LockedRoomEnterHints)
                .onEnter = () => PuzzleGameManager.SetObjective(StoryText.ObjSearchLockedRoom);
        }

        private static void BuildChair(Transform root, Vector3 pos, Quaternion rot)
        {
            var chair = new GameObject("Chair").transform;
            chair.SetParent(root, false);
            chair.SetPositionAndRotation(pos, rot);
            ChairPart(chair, "Seat", new Vector3(0, 0.45f, 0), new Vector3(0.46f, 0.05f, 0.44f), 0f, true);
            foreach (Vector2 leg in new[] { new Vector2(-0.2f, -0.19f), new Vector2(0.2f, -0.19f), new Vector2(-0.2f, 0.19f), new Vector2(0.2f, 0.19f) })
                ChairPart(chair, "Leg", new Vector3(leg.x, 0.225f, leg.y), new Vector3(0.04f, 0.45f, 0.04f), 0f, false);
            ChairPart(chair, "Back", new Vector3(0, 0.75f, -0.21f), new Vector3(0.46f, 0.55f, 0.04f), -6f, false);
        }

        private static void ChairPart(Transform chair, string name, Vector3 localPos, Vector3 scale, float tilt, bool collider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            if (!collider) Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(chair, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(tilt, 0f, 0f);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = woodMat;
        }

        private static void BuildCandle(Transform root, Vector3 pos)
        {
            float h = Random.Range(0.08f, 0.18f);
            GameObject wax = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(wax.GetComponent<Collider>());
            wax.transform.SetParent(root, false);
            wax.transform.position = pos + Vector3.up * h * 0.5f;
            wax.transform.localScale = new Vector3(0.05f, h * 0.5f, 0.05f);
            wax.GetComponent<Renderer>().sharedMaterial = waxMat;

            var lightGo = new GameObject("CandleLight");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.position = pos + Vector3.up * (h + 0.06f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.55f, 0.25f);
            light.range = 3.2f;
            light.intensity = 90f;
            light.shadows = LightShadows.None;
            lightGo.AddComponent<CandleFlicker>();
            candles.Add(light);
        }

        private static readonly string[] WallLines =
        {
            "它進不來", "它進不來", "它進不來", "寫滿就好了", "不要接電話", "不要回頭", "它在門口", "曉雨 對不起",
            "我沒有瘋", "藥是它的", "它進不來", "叩 叩 叩", "淑芬 回來", "它進不來",
        };

        private static void DressWall(Transform root, Vector3 point, Vector3 normal, float floorY, Vector3 doorPos, System.Random rng, bool mainWall)
        {
            Vector3 side = Vector3.Cross(Vector3.up, normal).normalized;
            Quaternion textRot = Quaternion.LookRotation(-normal, Vector3.up); // TMP text faces -forward

            int count = mainWall ? 16 : 8;
            for (int i = 0; i < count; i++)
            {
                float along = (float)rng.NextDouble() * 4.4f - 2.2f;
                float up = 0.5f + (float)rng.NextDouble() * 1.9f;
                Vector3 p = new Vector3(point.x, floorY + up, point.z) + side * along + normal * 0.012f;
                if (Flat(p - doorPos).magnitude < 1.1f) continue; // keep the door clear
                if (!Physics.Raycast(p + normal * 0.3f, -normal, out RaycastHit h, 0.5f, ~0, QueryTriggerInteraction.Ignore)) continue;

                if (i % 3 == 0)
                {
                    // A torn piece of paper pinned to the wall
                    Box("WallPaper", root, h.point + normal * 0.006f, new Vector3(0.2f, 0.27f, 0.004f), paperMat,
                        textRot * Quaternion.Euler(0, 0, (float)rng.NextDouble() * 30f - 15f));
                }
                string line = WallLines[rng.Next(WallLines.Length)];
                float size = line == "曉雨 對不起" ? 2.2f : 1.1f + (float)rng.NextDouble() * 1.2f;
                WallText(root, line, h.point + normal * 0.01f, textRot * Quaternion.Euler(0, 0, (float)rng.NextDouble() * 16f - 8f), size,
                    new Color(0.32f, 0.02f, 0.02f, 0.92f));
            }

            if (mainWall)
            {
                Vector3 big = new Vector3(point.x, floorY + 1.55f, point.z) + normal * 0.015f;
                WallText(root, "它　進　不　來", big, textRot, 4.2f, new Color(0.4f, 0.02f, 0.02f, 0.95f));
            }
        }

        public static GameObject WallText(Transform root, string text, Vector3 pos, Quaternion rot, float size, Color color)
        {
            var go = new GameObject("WallText");
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(pos, rot);
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.rectTransform.sizeDelta = new Vector2(4f, 1f);
            return go;
        }

        private static void OnFinalJournalRead()
        {
            if (runner != null) runner.StartCoroutine(runner.AfterFinalJournal());
        }

        // Called by the runner after the diary window is closed
        public static void GiveBreakerKey()
        {
            if (HasBreakerKey) return;
            HasBreakerKey = true;
            if (breakerKey != null && Inventory.Instance != null && Inventory.Instance.AddItem(breakerKey) && UIInventory.Instance != null)
                UIInventory.Instance.UpdateUI();
            PuzzleGameManager.Hint(StoryText.FinalJournalHints);
            PuzzleGameManager.SetObjective(StoryText.ObjBreaker);

            Transform breaker = FindBreaker();
            if (breaker != null)
            {
                Vector3 target = breaker.position;
                PuzzleGameManager.Instance?.StartGuidance("前往地下室配電箱", target, 0, () =>
                    Vector3.Distance(PlayerFeet() + Vector3.up * 1.2f, target) < 2.2f || PuzzleGameManager.Instance.IsPowerRestored);
            }
        }

        public static void SetCandles(bool on)
        {
            foreach (Light l in candles) if (l != null) l.enabled = on;
        }

        private static void CreateBreakerKeyItem()
        {
            breakerKey = ScriptableObject.CreateInstance<Item>();
            breakerKey.name = "BreakerKey";
            breakerKey.itemName = "Breaker Key";
            breakerKey.isStackable = false;
            breakerKey.maxStackSize = 1;
            breakerKey.keepWhenUsed = true;
            KeyPickup houseKey = Object.FindAnyObjectByType<KeyPickup>();
            if (houseKey != null && houseKey.KeyItem != null) breakerKey.icon = houseKey.KeyItem.icon;
        }

        // ---------- Notes around the house ----------

        private struct NoteSpot
        {
            public string title, body, prompt;
            public Vector3 pos;
            public float floor;
            public NoteSpot(string t, string b, string p, Vector3 position) { title = t; body = b; prompt = p; pos = position; floor = position.y; }
        }

        private static void PlaceNotes()
        {
            var root = new GameObject("Story_Notes").transform;
            var spots = new[]
            {
                new NoteSpot(StoryText.LettersTitle, StoryText.LettersBody, "按 [E] 查看信件", new Vector3(-7.6f, 0f, -2.8f)),
                new NoteSpot(StoryText.MedicineTitle, StoryText.MedicineBody, "按 [E] 查看藥袋", new Vector3(3.2f, 0f, -6.5f)),
                new NoteSpot(StoryText.ClinicTitle, StoryText.ClinicBody, "按 [E] 查看通知單", new Vector3(-13.5f, 0f, -12.4f)),
                new NoteSpot(StoryText.WifeLetterTitle, StoryText.WifeLetterBody, "按 [E] 查看信", new Vector3(-13.6f, 0f, -22.6f)),
                new NoteSpot(StoryText.MirrorTitle, StoryText.MirrorBody, "按 [E] 查看紙條", new Vector3(-16.4f, 3f, -19.6f)),
                new NoteSpot(StoryText.DrawingTitle, StoryText.DrawingBody, "按 [E] 查看圖畫", new Vector3(0.8f, 3f, -6.2f)),
                new NoteSpot(StoryText.TallyTitle, StoryText.TallyBody, "按 [E] 查看刻痕", new Vector3(-8.1f, -3f, -14.4f)),
            };

            int n = 0;
            foreach (NoteSpot s in spots)
            {
                Vector3 p = SurfaceNear(s.pos, s.floor);
                var paper = Box("Note_" + s.title, root, p + Vector3.up * 0.004f, new Vector3(0.17f, 0.006f, 0.22f), paperMat,
                    Quaternion.Euler(0f, 23f * n + 10f, 0f), true);
                paper.AddComponent<ReadableNote>().Setup(s.title, s.body, s.prompt);
                n++;
            }

            // A few more unopened envelopes on the floor by the front door
            var rng = new System.Random(3);
            for (int i = 0; i < 6; i++)
            {
                Vector3 p = new Vector3(-7.6f + (float)rng.NextDouble() * 1.2f - 0.6f, 0f, -2.8f + (float)rng.NextDouble() * 1.2f - 0.6f);
                p.y = FloorHeight(p, 0f) + 0.003f;
                Box("Envelope", root, p, new Vector3(0.22f, 0.004f, 0.11f), paperMat, Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0));
            }
        }

        // ---------- Helpers ----------

        /// <summary>Top of the furniture (or the floor) under a point; floor = height of that storey.</summary>
        private static Vector3 SurfaceNear(Vector3 p, float floor)
        {
            Vector3 origin = new Vector3(p.x, floor + 1.5f, p.z);
            foreach (RaycastHit h in SortedHits(origin, Vector3.down, 2.5f))
            {
                if (h.collider.isTrigger || h.normal.y < 0.7f) continue;
                if (h.point.y < floor - 0.5f || h.point.y > floor + 1.3f) continue;
                return h.point;
            }
            return new Vector3(p.x, floor + 0.01f, p.z);
        }

        public static float FloorHeight(Vector3 p, float floor)
        {
            Vector3 origin = new Vector3(p.x, floor + 1.2f, p.z);
            foreach (RaycastHit h in SortedHits(origin, Vector3.down, 2.5f))
            {
                if (h.collider.isTrigger || h.normal.y < 0.7f) continue;
                if (h.point.y < floor - 0.5f || h.point.y > floor + 0.4f) continue;
                return h.point.y;
            }
            return floor;
        }

        private static RaycastHit[] SortedHits(Vector3 origin, Vector3 dir, float dist)
        {
            RaycastHit[] hits = Physics.RaycastAll(origin, dir, dist, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            return hits;
        }

        private static Vector3 DoorPosition()
        {
            Transform door = ManorSetup.FindByPath(LockedRoomDoorPath);
            return door != null ? ManorSetup.GetBounds(door).center : new Vector3(-5.5f, 1f, -13f);
        }

        // A point in the corridor just outside the locked room's door
        private static Vector3 LockedRoomDoorFront()
        {
            Vector3 d = DoorPosition();
            Vector3 outward = Flat(d - LockedRoomCenter).normalized;
            Vector3 p = d + outward * 0.9f;
            p.y = 0f;
            return p;
        }

        public static bool InLockedRoom(Vector3 feet)
        {
            return feet.x > -5.4f && feet.x < -1.6f && feet.z > -15.9f && feet.z < -10.2f && feet.y < 1.5f;
        }

        public static Transform FindBreaker()
        {
            foreach (ITOLightSwitch sw in Object.FindObjectsByType<ITOLightSwitch>(FindObjectsInactive.Include))
                if (sw.name == BreakerName) return sw.transform;
            return null;
        }

        public static Vector3 PlayerFeet()
        {
            FpsController fps = Object.FindAnyObjectByType<FpsController>();
            return fps != null ? fps.transform.position + Vector3.down * 0.9f : Vector3.zero;
        }

        public static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    }

    /// <summary>Runs the timed story events (scares, knocking, the breaker key).</summary>
    public class StoryRunner : MonoBehaviour
    {
        private bool watcherArmed, watcherDone, writingSeen;
        private GameObject watcher, wallWriting;
        private float watcherLookTime, watcherLife, nextKnock;
        private Transform breaker;

        public void ArmWatcher() { watcherArmed = true; }

        private void Update()
        {
            PuzzleGameManager m = PuzzleGameManager.Instance;
            Camera cam = Camera.main;
            if (m == null || cam == null || m.IsGameOver) return;

            UpdateWatcher(cam);
            UpdateKnocking(m, cam);
            UpdateWallWriting(cam);
        }

        // ---------- The figure at the end of the 2F corridor ----------

        private void UpdateWatcher(Camera cam)
        {
            if (!watcherArmed || watcherDone || PuzzleGameManager.Instance.IsMenuOpen) return;
            Vector3 feet = StoryContent.PlayerFeet();

            if (watcher == null)
            {
                if (feet.y < 2.2f) return; // wait until the player is upstairs
                Vector3 end = feet.z < -14f ? new Vector3(-7.2f, 3f, -4.6f) : new Vector3(-7.2f, 3f, -26.6f);
                end.y = StoryContent.FloorHeight(end, 3f);
                Vector3 head = end + Vector3.up * 1.8f;
                if (Physics.Linecast(cam.transform.position, head, ~0, QueryTriggerInteraction.Ignore)) return; // not visible from here
                watcher = BuildWatcher(end, Quaternion.LookRotation(StoryContent.Flat(feet - end).normalized + Vector3.forward * 0.001f));
                watcherLife = 0f;
                watcherLookTime = 0f;
                return;
            }

            watcherLife += Time.deltaTime;
            Vector3 to = watcher.transform.position + Vector3.up * 1.5f - cam.transform.position;
            bool looking = Vector3.Angle(cam.transform.forward, to) < 14f;
            if (looking) watcherLookTime += Time.deltaTime;
            watcher.transform.rotation = Quaternion.LookRotation(StoryContent.Flat(-to).normalized + Vector3.forward * 0.001f);

            if (to.magnitude < 7f || watcherLookTime > 0.8f)
            {
                StoryFx.PlayWhisper(watcher.transform.position, 0.9f);
                LightFlicker.BurstNear(watcher.transform.position, 14f);
                CameraShaker.Shake(0.5f, 0.04f);
                Destroy(watcher);
                watcherDone = true;
                PuzzleGameManager.Instance.ShowStartledSubtitle(StoryText.WatcherSubtitle, 0.5f);
            }
            else if (watcherLife > 30f && !looking)
            {
                Destroy(watcher); // it was never noticed; try again next time upstairs
                watcher = null;
            }
        }

        private static GameObject BuildWatcher(Vector3 feet, Quaternion rot)
        {
            var root = new GameObject("Watcher");
            root.transform.SetPositionAndRotation(feet, rot);
            Material dark = GhostJumpscare.MakeGhostMaterial(new Color(0.01f, 0.01f, 0.015f, 0.88f), Color.black);
            GhostJumpscare.Part(root.transform, PrimitiveType.Capsule, new Vector3(0, 1.0f, 0), new Vector3(0.42f, 0.9f, 0.3f), dark);
            GhostJumpscare.Part(root.transform, PrimitiveType.Sphere, new Vector3(0, 2.08f, 0.02f), new Vector3(0.26f, 0.34f, 0.26f), dark);
            var armL = GhostJumpscare.Part(root.transform, PrimitiveType.Capsule, new Vector3(-0.27f, 1.05f, 0), new Vector3(0.08f, 0.62f, 0.08f), dark);
            armL.localRotation = Quaternion.Euler(0, 0, 4f);
            var armR = GhostJumpscare.Part(root.transform, PrimitiveType.Capsule, new Vector3(0.27f, 1.05f, 0), new Vector3(0.08f, 0.62f, 0.08f), dark);
            armR.localRotation = Quaternion.Euler(0, 0, -4f);
            return root;
        }

        // ---------- After the safe: footsteps and writing on the wall ----------

        public IEnumerator BlackoutScares()
        {
            yield return new WaitForSeconds(9f);
            while (PuzzleGameManager.Instance != null && PuzzleGameManager.Instance.IsMenuOpen) yield return null;
            Camera cam = Camera.main;
            if (cam == null) yield break;

            for (int i = 0; i < 5; i++)
            {
                Vector3 behind = cam.transform.position - StoryContent.Flat(cam.transform.forward).normalized * (3.2f - i * 0.45f) + Vector3.down * 1.5f;
                StoryFx.PlayFootstep(behind, 0.75f);
                yield return new WaitForSeconds(0.55f);
            }
            PuzzleGameManager.Instance?.ShowStartledSubtitle(StoryText.FootstepsSubtitle, 0f);
            CreateWallWriting();
        }

        private void CreateWallWriting()
        {
            // On the 2F corridor wall next to the top of the stairs
            Vector3 eye = new Vector3(-7.2f, 4.5f, -20.5f);
            if (!Physics.Raycast(eye, Vector3.left, out RaycastHit hit, 3f, ~0, QueryTriggerInteraction.Ignore)) return;
            var root = new GameObject("Story_WallWriting").transform;
            Quaternion rot = Quaternion.LookRotation(-hit.normal, Vector3.up);
            Color red = new Color(0.45f, 0.02f, 0.02f, 0.95f);
            StoryContent.WallText(root, "下　來", hit.point + hit.normal * 0.02f, rot, 5f, red);
            StoryContent.WallText(root, "下來 下來 下來 下來", hit.point + hit.normal * 0.02f + Vector3.down * 0.55f, rot * Quaternion.Euler(0, 0, -4f), 1.6f, red);
            StoryContent.WallText(root, "下來", hit.point + hit.normal * 0.02f + Vector3.up * 0.55f + Vector3.Cross(Vector3.up, hit.normal) * 0.8f, rot * Quaternion.Euler(0, 0, 9f), 1.4f, red);
            wallWriting = root.gameObject;
        }

        private void UpdateWallWriting(Camera cam)
        {
            if (wallWriting == null || writingSeen || PuzzleGameManager.Instance.IsMenuOpen) return;
            Vector3 to = wallWriting.transform.GetChild(0).position - cam.transform.position;
            if (to.magnitude > 5.5f || Vector3.Angle(cam.transform.forward, to) > 25f) return;
            writingSeen = true;
            StoryFx.PlayWhisper(wallWriting.transform.GetChild(0).position, 0.6f);
            PuzzleGameManager.Instance.ShowStartledSubtitle(StoryText.WallWritingSubtitle, 0f);
        }

        // ---------- Knocking inside the breaker box (basement, while the power is out) ----------

        private void UpdateKnocking(PuzzleGameManager m, Camera cam)
        {
            if (!m.IsPowerOut || m.IsPowerRestored) return;
            if (cam.transform.position.y > -0.5f) return; // only when in the basement
            if (Time.time < nextKnock) return;
            if (breaker == null) breaker = StoryContent.FindBreaker();
            if (breaker == null) return;
            StoryFx.PlayKnocks(breaker.position, 1f);
            nextKnock = Time.time + Random.Range(5f, 8f);
        }

        // ---------- The last diary ----------

        public IEnumerator AfterFinalJournal()
        {
            // wait for the diary window to close
            yield return null;
            while (PuzzleGameManager.Instance != null && PuzzleGameManager.Instance.IsMenuOpen) yield return null;
            yield return new WaitForSeconds(0.6f);

            Camera cam = Camera.main;
            StoryContent.SetCandles(false);
            if (cam != null) StoryFx.PlayWhisper(cam.transform.position + cam.transform.right * 0.4f, 1f);
            PuzzleGameManager.Instance?.ShowStartledSubtitle(StoryText.WhisperSubtitle, 0.4f);
            CameraShaker.Shake(0.4f, 0.03f);
            yield return new WaitForSeconds(1.6f);
            StoryContent.SetCandles(true);
            yield return new WaitForSeconds(0.4f);
            while (PuzzleGameManager.PickupBlocked) yield return null;
            StoryContent.GiveBreakerKey();
        }

        // ---------- The power is back ----------

        public IEnumerator ThankYou()
        {
            yield return new WaitForSeconds(7f);
            while (PuzzleGameManager.PickupBlocked) yield return null;
            Camera cam = Camera.main;
            if (cam != null) StoryFx.PlayWhisper(cam.transform.position - cam.transform.forward * 0.6f, 0.45f);
            PuzzleGameManager.Hint(StoryText.ThankYouWhisper);
        }
    }

    /// <summary>Candle light that wavers.</summary>
    public class CandleFlicker : MonoBehaviour
    {
        private Light l;
        private float baseIntensity, seed;

        private void Awake()
        {
            l = GetComponent<Light>();
            baseIntensity = l.intensity;
            seed = Random.value * 10f;
        }

        private void Update()
        {
            float n = Mathf.PerlinNoise(seed, Time.time * 6f);
            l.intensity = baseIntensity * (0.6f + 0.6f * n);
        }
    }

    /// <summary>Story sounds made in code: whispers, footsteps, knocking.</summary>
    public static class StoryFx
    {
        private const int Rate = 44100;
        private static AudioClip whisper, footstep, knocks;

        public static void PlayWhisper(Vector3 pos, float volume)
        {
            if (whisper == null) whisper = MakeWhisper();
            Play(whisper, pos, volume, Random.Range(0.92f, 1.05f), 0.8f);
        }

        public static void PlayFootstep(Vector3 pos, float volume)
        {
            if (footstep == null) footstep = MakeFootstep();
            Play(footstep, pos, volume, Random.Range(0.9f, 1.1f), 1f);
        }

        public static void PlayKnocks(Vector3 pos, float volume)
        {
            if (knocks == null) knocks = MakeKnocks();
            Play(knocks, pos, volume, Random.Range(0.95f, 1.03f), 1f);
        }

        private static void Play(AudioClip clip, Vector3 pos, float volume, float pitch, float spatial)
        {
            var go = new GameObject("Sfx_" + clip.name);
            go.transform.position = pos;
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.volume = volume;
            s.pitch = pitch;
            s.spatialBlend = spatial;
            s.minDistance = 1.2f;
            s.maxDistance = 18f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.Play();
            Object.Destroy(go, clip.length / pitch + 0.2f);
        }

        // Breathy noise shaped into a few unclear syllables
        private static AudioClip MakeWhisper()
        {
            var rng = new System.Random(11);
            int n = (int)(Rate * 2.4f);
            var data = new float[n];
            float lp = 0f, hp = 0f, prev = 0f;
            float[] starts = { 0.05f, 0.42f, 0.7f, 1.15f, 1.5f, 1.85f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                lp += (noise - lp) * 0.35f;          // soften
                hp = lp - prev; prev = lp;           // keep the hissy part
                float env = 0f;
                foreach (float st in starts)
                {
                    float d = t - st;
                    if (d > 0f && d < 0.32f) env = Mathf.Max(env, Mathf.Sin(d / 0.32f * Mathf.PI));
                }
                float formant = 0.6f + 0.4f * Mathf.Sin(t * 2f * Mathf.PI * 5.5f);
                data[i] = (hp * 2.2f + lp * 0.5f) * env * formant * 0.5f;
            }
            var clip = AudioClip.Create("Whisper", n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeFootstep()
        {
            var rng = new System.Random(5);
            int n = (int)(Rate * 0.4f);
            var data = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                lp += (noise - lp) * 0.08f;
                float thud = Mathf.Sin(t * 2f * Mathf.PI * 70f) * Mathf.Exp(-t * 28f);
                float creak = t > 0.05f ? Mathf.Sin(t * 2f * Mathf.PI * (320f + 40f * Mathf.Sin(t * 30f))) * Mathf.Exp(-(t - 0.05f) * 14f) * 0.12f : 0f;
                data[i] = (thud * 0.9f + lp * Mathf.Exp(-t * 20f) * 1.4f + creak) * 0.8f;
            }
            var clip = AudioClip.Create("Footstep", n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // Three slow knocks on metal from inside the box
        private static AudioClip MakeKnocks()
        {
            int n = (int)(Rate * 2.0f);
            var data = new float[n];
            float[] hits = { 0f, 0.55f, 1.1f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float v = 0f;
                foreach (float h in hits)
                {
                    float d = t - h;
                    if (d < 0f || d > 0.5f) continue;
                    v += (Mathf.Sin(d * 2f * Mathf.PI * 95f) * 0.8f + Mathf.Sin(d * 2f * Mathf.PI * 410f) * 0.25f +
                          Mathf.Sin(d * 2f * Mathf.PI * 1230f) * 0.08f) * Mathf.Exp(-d * 22f);
                }
                data[i] = v * 0.85f;
            }
            var clip = AudioClip.Create("Knocks", n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
