namespace FpsHorrorKit
{
    using UnityEngine;

    /// <summary>
    /// Sets up the puzzle objects of the Manor of Mist when the game starts:
    /// the safe in the study (Room_5), the diary on the study desk,
    /// the locked Killer room door and the locked toilet door.
    /// Everything is found by name, so nothing has to be wired in the Inspector.
    /// </summary>
    public static class ManorSetup
    {
        public const string SafePassword = "1998";

        public const string StudyCabinetPath = "Environment/Interior Environments/Room_5/Furnitures/VintageCabinet";
        private const string StudyDeskPath = "Environment/Interior Environments/Room_5/Furnitures/Desk";
        private const string DiaryPath = "Interactable Objects/ITO_Paper_a";
        private const string KillerDoorPath = "Environment/Doors/Single_Door_1";
        private const string ToiletDoorPath = "Environment/Doors/Single_Door_2";
        private const string FrontDoorPath = "Environment/Doors/OutDoor_2";
        private const string BookPath = "BOOK/NPC";
        private const string Room8DoorPath = "Environment/Doors/GothicDoor_4";
        private const string ItoDiaryPath = "Interactable Objects/ITO_Paper_a";
        private const string JumpscareSubtitle = "剛剛那是什麼?";
        private const string BasementDoorPath = "Environment/Doors/Glass_Door_8";

        // Line spacing for the text on the ITO diary page (TextMeshPro units; negative = tighter)
        private const float ItoDiaryLineSpacing = -38f;

        public static void Run()
        {
            Item killerKey;
            SafeBox sceneSafe = Object.FindAnyObjectByType<SafeBox>();

            if (sceneSafe != null && sceneSafe.Key != null && sceneSafe.Key.KeyItem != null)
            {
                // The safe was built in the editor (ManorSceneBuilder) and saved in the scene.
                killerKey = sceneSafe.Key.KeyItem;
            }
            else
            {
                // Fallback: build everything at runtime.
                killerKey = CreateKillerKeyItem();
                if (sceneSafe == null) PlaceSafe(killerKey);
                PlaceDiaryOnDesk();
            }

            if (killerKey != null) killerKey.keepWhenUsed = true;
            LockKillerDoor(killerKey);
            LockToiletDoor();
            SetUpFrontDoor();
            SetUpBook();
            ResetLantern();
            SetUpRoom8Jumpscare();
            TightenItoDiaryText();
            ItemGlint.Add(FindByPath("Pickup_HouseKey")); // the first key glints so it is easy to spot
            AtmosphereFx.Setup();                         // fog and flickering lights
            DisableCamera();
            AddRoomHints();
            AddReadPrompts();
            SetUpDoorScare(BasementDoorPath, "是誰……在那裡？！", 2.4f, 11f);
            StoryContent.Build();                         // the owner's story: locked room, notes, scares
            CorpseCabinet.ReplaceHidingSystems();         // no hiding: the basement cabinet holds the owner's body
        }

        // The photo camera on the 1F cabinet is only decoration now
        private static void DisableCamera()
        {
            foreach (ITOCamera cam in Object.FindObjectsByType<ITOCamera>(FindObjectsInactive.Include))
                Object.Destroy(cam);
        }

        // Room 5 (study) and Room 8 have their lights off: tell the player about the switch
        private static void AddRoomHints()
        {
            AreaHint study = AreaHint.Create("Room5", new Vector3(1.8f, 4.4f, -22.9f), new Vector3(8.6f, 3f, 9.6f),
                "書房好暗……門旁邊的牆上有電燈開關，看著它按 E 就能開燈");
            study.onEnter = () => PuzzleGameManager.SetObjective(StoryText.ObjStudy);
            if (PuzzleGameManager.Instance != null) PuzzleGameManager.Instance.RegisterRoom5Hint(study);

            AreaHint.Create("Room8", new Vector3(-13.8f, 4.4f, -8.25f), new Vector3(9.8f, 3f, 8.4f),
                "好暗……門邊的牆上好像有電燈開關，看著它按 E 就能開燈");
        }

        // Things that can be read or inspected show "按 E 觀看" when the player is close and looking at them
        // ("按 Q 關閉" appears at the bottom of the screen while inspecting)
        private static void AddReadPrompts()
        {
            foreach (InspectSystem inspect in Object.FindObjectsByType<InspectSystem>(FindObjectsInactive.Exclude))
            {
                inspect.interactText = "按 [E] 觀看";
                ProximityPrompt.Add(inspect.gameObject);
            }
            foreach (ITOInfoMessage message in Object.FindObjectsByType<ITOInfoMessage>(FindObjectsInactive.Exclude))
                ProximityPrompt.Add(message.gameObject);
        }

        // A ghost rushes out the first time this drag-to-open door is opened
        private static void SetUpDoorScare(string path, string subtitle, float distance, float speed)
        {
            Transform doorRoot = FindByPath(path);
            DragToOpenSystem door = doorRoot != null ? doorRoot.GetComponentInChildren<DragToOpenSystem>(true) : null;
            if (door == null)
            {
                Debug.LogWarning("ManorSetup: door not found for jumpscare: " + path);
                return;
            }
            bool done = false;
            door.Opened += () =>
            {
                if (done) return;
                done = true;
                Collider col = door.GetComponent<Collider>();
                Vector3 center = col != null ? col.bounds.center : door.transform.position;
                GhostJumpscare.Play(center, subtitle, distance, speed);
            };
        }

        // The first time the Room 8 door opens, a screaming ghost rushes out
        private static void SetUpRoom8Jumpscare()
        {
            Transform doorRoot = FindByPath(Room8DoorPath);
            DragToOpenSystem door = doorRoot != null ? doorRoot.GetComponentInChildren<DragToOpenSystem>(true) : null;
            if (door == null)
            {
                Debug.LogWarning("ManorSetup: Room 8 door (GothicDoor_4) not found.");
                return;
            }

            bool done = false;
            door.Opened += () =>
            {
                if (done) return;
                done = true;
                Collider col = door.GetComponent<Collider>();
                Vector3 center = col != null ? col.bounds.center : door.transform.position;
                GhostJumpscare.Play(center, JumpscareSubtitle);
            };
        }

        private static void TightenItoDiaryText()
        {
            Transform diary = FindByPath(ItoDiaryPath);
            if (diary == null) return;
            foreach (TMPro.TMP_Text text in diary.GetComponentsInChildren<TMPro.TMP_Text>(true))
            {
                text.text = text.text.Replace("\r\n", "\n"); // avoid double line breaks
                text.lineSpacing = ItoDiaryLineSpacing;
                text.paragraphSpacing = 0f;
            }
        }

        private static void SetUpBook()
        {
            Transform book = FindByPath(BookPath);
            if (book == null)
            {
                Debug.LogWarning("ManorSetup: BOOK/NPC not found.");
                return;
            }
            BookPickup.MakePickable(book.gameObject);
        }

        // With "Reload Domain" off, item flags survive between Play sessions.
        // The lantern is still lying in the house, so the player must not start with it.
        private static void ResetLantern()
        {
            // Empty hands at the start: hide the held lantern, its flame and its icon
            ItemUsageSystem usage = Object.FindAnyObjectByType<ItemUsageSystem>();
            if (usage != null && Object.FindAnyObjectByType<ITOLantern>() != null)
            {
                if (usage.lantern != null) usage.lantern.SetActive(false);
                if (usage._light != null) usage._light.SetActive(false);
                if (usage._lanternCanvas != null) usage._lanternCanvas.SetActive(false);
            }

            foreach (ITOLantern lantern in Object.FindObjectsByType<ITOLantern>(FindObjectsInactive.Exclude))
            {
                if (lantern.LanternItem == null) continue;
                lantern.LanternItem.hasItem = false;
                lantern.LanternItem.canUseItem = false;
                lantern.LanternItem.isUsingItem = false;
            }
        }

        // ---------- Setup steps ----------

        private static Item CreateKillerKeyItem()
        {
            Item key = ScriptableObject.CreateInstance<Item>();
            key.name = "KillerRoomKey";
            key.itemName = "Old Key";
            key.isStackable = false;
            key.maxStackSize = 1;

            // Reuse the house key icon for the inventory slot
            KeyPickup houseKey = Object.FindAnyObjectByType<KeyPickup>();
            if (houseKey != null && houseKey.KeyItem != null) key.icon = houseKey.KeyItem.icon;
            return key;
        }

        // The study cabinet is a tall hutch. Its lower counter top is at y = 1.142 (local),
        // and the free part of the counter (in front of the upper glass doors) is z = 0.09 .. 0.41.
        public static readonly Vector3 SafeLocalPosition = new Vector3(0f, 1.142f, 0.25f);

        private static void PlaceSafe(Item killerKey)
        {
            Transform cabinet = FindByPath(StudyCabinetPath);
            if (cabinet == null)
            {
                Debug.LogWarning("ManorSetup: study VintageCabinet not found, safe not placed.");
                return;
            }

            Vector3 position = cabinet.TransformPoint(SafeLocalPosition);
            Quaternion rotation = Quaternion.LookRotation(cabinet.forward, Vector3.up); // cabinet doors face local +Z
            SafeBox.Create(position, rotation, SafePassword, killerKey);
            Debug.Log("ManorSetup: safe placed at " + position);
        }

        public static void PlaceDiaryOnDesk()
        {
            Transform diary = FindByPath(DiaryPath);
            Transform desk = FindByPath(StudyDeskPath);
            if (diary == null || desk == null)
            {
                Debug.LogWarning("ManorSetup: diary or study desk not found.");
                return;
            }

            Bounds deskBounds = GetBounds(desk);
            Bounds diaryBounds = GetBounds(diary);
            float lift = diary.position.y - diaryBounds.min.y; // distance from pivot to bottom of the paper
            diary.position = new Vector3(deskBounds.center.x, deskBounds.max.y + lift + 0.003f, deskBounds.center.z);
        }

        private static void LockKillerDoor(Item killerKey)
        {
            DoorSystem door = FindDoor(KillerDoorPath);
            if (door != null) door.ConfigureKeyLock(killerKey, StoryText.KillerDoorLocked, "按 [E] 使用鑰匙");
        }

        private static void LockToiletDoor()
        {
            DoorSystem door = FindDoor(ToiletDoorPath);
            if (door != null) door.ConfigurePermanentLock("鎖住了", "鎖住了。");
        }

        // OutDoor_2 is a plain model: add ExitDoor to every object that holds its colliders.
        private static void SetUpFrontDoor()
        {
            Transform door = FindByPath(FrontDoorPath);
            if (door == null)
            {
                Debug.LogWarning("ManorSetup: front door OutDoor_2 not found.");
                return;
            }

            var done = new System.Collections.Generic.HashSet<GameObject>();
            foreach (Collider col in door.GetComponentsInChildren<Collider>(true))
            {
                if (done.Add(col.gameObject) && col.GetComponent<ExitDoor>() == null)
                    col.gameObject.AddComponent<ExitDoor>();
            }
            if (done.Count == 0) Debug.LogWarning("ManorSetup: OutDoor_2 has no collider to click.");
        }

        // ---------- Helpers ----------

        private static DoorSystem FindDoor(string path)
        {
            Transform root = FindByPath(path);
            DoorSystem door = root != null ? root.GetComponentInChildren<DoorSystem>(true) : null;
            if (door == null) Debug.LogWarning("ManorSetup: door not found at " + path);
            return door;
        }

        public static Transform FindByPath(string path)
        {
            GameObject go = GameObject.Find(path);
            if (go != null) return go.transform;

            // Fallback: match the last part of the path by name
            string leaf = path.Substring(path.LastIndexOf('/') + 1);
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
            {
                if (t.name == leaf && GetPath(t).EndsWith(path)) return t;
            }
            return null;
        }

        private static string GetPath(Transform t)
        {
            string path = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }

        public static Bounds GetBounds(Transform root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(root.position, Vector3.one * 0.1f);
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }
    }
}
