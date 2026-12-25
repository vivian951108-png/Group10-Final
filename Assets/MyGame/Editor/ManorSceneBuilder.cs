namespace FpsHorrorKit.EditorTools
{
    using System.Collections.Generic;
    using System.IO;
    using UnityEditor;
    using UnityEditor.SceneManagement;
    using UnityEngine;
    using UnityEngine.Rendering.HighDefinition;

    /// <summary>
    /// Builds the study safe (and moves the diary onto the study desk) as real scene objects,
    /// so they can be seen and moved in Edit mode. Runs automatically once when MainScene is open
    /// and has no safe yet. Can also be run from the menu: Tools > Manor of Mist > Build Safe.
    /// Remember to save the scene afterwards.
    /// </summary>
    [InitializeOnLoad]
    public static class ManorSceneBuilder
    {
        private const string AssetFolder = "Assets/MyGame/Safe";
        private const string HouseKeyPath = "Assets/MyGame/HouseKey.asset";

        static ManorSceneBuilder()
        {
            EditorApplication.delayCall += AutoBuild;
            EditorApplication.delayCall += FixStartScreenImport;
            EditorApplication.delayCall += EnsureFxMaterials;
        }

        // Transparent effect materials must exist as assets, otherwise a build leaves out the
        // transparent shader variant and the mist / ghosts show up as solid white blocks.
        private const string FxFolder = "Assets/MyGame/Resources";

        private static void EnsureFxMaterials()
        {
            if (!AssetDatabase.IsValidFolder(FxFolder)) AssetDatabase.CreateFolder("Assets/MyGame", "Resources");

            string texPath = FxFolder + "/FX_MistTex.png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(texPath) == null)
            {
                File.WriteAllBytes(texPath, MakeMistTexture(128).EncodeToPNG());
                AssetDatabase.ImportAsset(texPath);
                if (AssetImporter.GetAtPath(texPath) is TextureImporter ti)
                {
                    ti.alphaIsTransparency = true;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    ti.mipmapEnabled = false;
                    ti.SaveAndReimport();
                }
            }

            if (AssetDatabase.LoadAssetAtPath<Material>(FxFolder + "/FX_Mist.mat") == null)
            {
                Material mist = TransparentUnlit(new Color(0.62f, 0.66f, 0.72f, 0.16f));
                mist.SetTexture("_UnlitColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
                HDMaterial.ValidateMaterial(mist);
                AssetDatabase.CreateAsset(mist, FxFolder + "/FX_Mist.mat");
            }

            if (AssetDatabase.LoadAssetAtPath<Material>(FxFolder + "/FX_Ghost.mat") == null)
            {
                Material ghost = TransparentUnlit(new Color(0.85f, 0.9f, 1f, 0.2f));
                HDMaterial.ValidateMaterial(ghost);
                AssetDatabase.CreateAsset(ghost, FxFolder + "/FX_Ghost.mat");
            }
            AssetDatabase.SaveAssets();
        }

        private static Material TransparentUnlit(Color color)
        {
            var mat = new Material(Shader.Find("HDRP/Unlit"));
            mat.SetColor("_UnlitColor", color);
            HDMaterial.SetSurfaceType(mat, true); // transparent
            mat.SetFloat("_BlendMode", 0f);       // alpha blend
            mat.SetFloat("_DoubleSidedEnable", 1f);
            return mat;
        }

        private static Texture2D MakeMistTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float ox = 13.7f, oy = 41.2f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size - 0.5f, v = (float)y / size - 0.5f;
                    float radial = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v) * 2f);
                    float n = Mathf.PerlinNoise(ox + x * 0.05f, oy + y * 0.05f) * 0.65f + Mathf.PerlinNoise(ox + x * 0.13f, oy + y * 0.13f) * 0.35f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(radial * radial * (0.4f + n))));
                }
            }
            tex.Apply();
            return tex;
        }

        // Keep the start screen picture sharp: no power-of-two resize, no mipmaps
        private static void FixStartScreenImport()
        {
            const string path = "Assets/MyGame/Resources/StartScreen.png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            if (importer.npotScale == TextureImporterNPOTScale.None && !importer.mipmapEnabled) return;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }

        private const string RockingChairPath = "Environment/Interior Environments/Room_7/Furniture/Rockingchair";
        private const string Room7BedPath = "Environment/Interior Environments/Room_7/Furniture/GothicBed";
        private const string Room7Path = "Environment/Interior Environments/Room_7";
        private const string BloodGroupName = "BloodStains_Room7";
        private const string ClutterGroupName = "Basement_Clutter_v2";
        private const string OldClutterGroupName = "Basement_Clutter";
        private const string PropsFolder = "Assets/FpsHorrorKit/Prefabs/Props/";
        private const string BookPath = "BOOK/NPC";
        private const string FirstKeyPath = "Pickup_HouseKey";
        private const string Room3CabinetPath = "Environment/Interior Environments/Room_3/Furniture/VintageCabinet";
        private const string NotesGroupName = "Explore_Notes";
        // On the lower counter of the Room 3 cabinet, a little to the side, at chest height
        private static readonly Vector3 KeyCounterLocal = new Vector3(0.45f, 1.142f, 0.27f);
        private const string HandPrintDecalMaterialGuid = "27e712b3bcaa8664484ceb9afa27a2cc";

        private static void AutoBuild()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorSceneManager.GetActiveScene().name != "MainScene") return;
            if (Object.FindAnyObjectByType<SafeBox>() == null) Build();
            if (Object.FindAnyObjectByType<DiaryPickup>() == null) BuildDiary();
            if (GameObject.Find(BloodGroupName) == null) BuildBloodStains();
            if (GameObject.Find(ClutterGroupName) == null) BuildBasementClutter();
            if (!BookHasCover()) BuildBookCover();
            if (!KeyIsOnCounter()) MoveFirstKey();
            if (GameObject.Find(NotesGroupName) == null) BuildExploreNotes();
        }

        [MenuItem("Tools/Manor of Mist/Build Safe")]
        public static void Build()
        {
            Transform cabinet = ManorSetup.FindByPath(ManorSetup.StudyCabinetPath);
            if (cabinet == null)
            {
                Debug.LogWarning("ManorSceneBuilder: study VintageCabinet not found.");
                return;
            }

            SafeBox old = Object.FindAnyObjectByType<SafeBox>();
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

            EnsureFolder();
            Item killerKey = GetOrCreateKillerKey();
            Material steel = GetOrCreateMaterial("SafeSteel", SafeBox.SteelColor, 0.85f, 0.45f);
            Material darkSteel = GetOrCreateMaterial("SafeDarkSteel", SafeBox.DarkSteelColor, 0.6f, 0.3f);
            Material brass = GetOrCreateMaterial("SafeBrass", SafeBox.BrassColor, 1f, 0.7f);

            Vector3 position = cabinet.TransformPoint(ManorSetup.SafeLocalPosition);
            Quaternion rotation = Quaternion.LookRotation(cabinet.forward, Vector3.up);
            SafeBox safe = SafeBox.Create(position, rotation, ManorSetup.SafePassword, killerKey, steel, darkSteel, brass);

            GameObject group = GameObject.Find("Interactable Objects");
            if (group != null) safe.transform.SetParent(group.transform, true);
            Undo.RegisterCreatedObjectUndo(safe.gameObject, "Build Safe");

            Transform diary = ManorSetup.FindByPath("Interactable Objects/ITO_Paper_a");
            if (diary != null) Undo.RecordObject(diary, "Move Diary");
            ManorSetup.PlaceDiaryOnDesk();

            EditorSceneManager.MarkSceneDirty(safe.gameObject.scene);
            Selection.activeGameObject = safe.gameObject;
            Debug.Log("ManorSceneBuilder: safe built on the study cabinet. Save the scene (Ctrl+S) to keep it.");
        }

        // ---------- Room 7 diary ----------

        [MenuItem("Tools/Manor of Mist/Build Room 7 Diary")]
        public static void BuildDiary()
        {
            Transform chair = ManorSetup.FindByPath(RockingChairPath);
            if (chair == null)
            {
                Debug.LogWarning("ManorSceneBuilder: Room_7 Rockingchair not found.");
                return;
            }

            DiaryPickup old = Object.FindAnyObjectByType<DiaryPickup>();
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

            EnsureFolder();
            Item diaryItem = GetOrCreateDiaryItem();
            Material paperMat = GetOrCreateTexturedMaterial("DiaryPaper", MakePaperTexture(512, 683, true));

            Vector3 seat = FindSeat(chair);
            var paper = GameObject.CreatePrimitive(PrimitiveType.Cube);
            paper.name = "Diary_Room7";
            paper.transform.position = seat + Vector3.up * 0.004f;
            paper.transform.rotation = Quaternion.Euler(0f, chair.eulerAngles.y + 18f, 0f);
            paper.transform.localScale = new Vector3(0.21f, 0.004f, 0.28f);
            paper.GetComponent<Renderer>().sharedMaterial = paperMat;

            // A larger click area than the thin paper itself
            var box = paper.GetComponent<BoxCollider>();
            box.size = new Vector3(1.3f, 20f, 1.3f);
            box.center = new Vector3(0f, 8f, 0f);

            var diary = paper.AddComponent<DiaryPickup>();
            diary.Setup(diaryItem, "11月17日，星期三，凌晨 3:17", DiaryPickup.DefaultBody);

            GameObject group = GameObject.Find("Interactable Objects");
            if (group != null) paper.transform.SetParent(group.transform, true);
            Undo.RegisterCreatedObjectUndo(paper, "Build Diary");
            EditorSceneManager.MarkSceneDirty(paper.scene);
            Debug.Log("ManorSceneBuilder: diary placed on the Room_7 rocking chair. Save the scene (Ctrl+S) to keep it.");
        }

        // Finds the seat of the chair by casting rays at its mesh (the chair has no collider of its own).
        private static Vector3 FindSeat(Transform chair)
        {
            return FindSurface(chair, 0.3f, 0.75f, Vector2.zero);
        }

        // Finds a flat, upward-facing surface of a piece of furniture (seat, table top, carpet)
        // between minHeight and maxHeight above its base, near its centre (+ offset).
        private static Vector3 FindSurface(Transform chair, float minHeight, float maxHeight, Vector2 offset)
        {
            Bounds b = ManorSetup.GetBounds(chair);
            b.center += new Vector3(offset.x, 0f, offset.y);
            var temp = new List<MeshCollider>();
            bool hasLod0 = false;
            foreach (MeshFilter mf in chair.GetComponentsInChildren<MeshFilter>())
                if (mf.name.Contains("LOD0")) hasLod0 = true;
            foreach (MeshFilter mf in chair.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || (hasLod0 && !mf.name.Contains("LOD0"))) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                temp.Add(mc);
            }
            Physics.SyncTransforms();

            Vector3 best = new Vector3(b.center.x, b.min.y + (minHeight + maxHeight) * 0.5f, b.center.z); // fallback
            float bestDist = float.MaxValue;
            for (int i = -4; i <= 4; i++)
            {
                for (int j = -4; j <= 4; j++)
                {
                    Vector3 origin = new Vector3(b.center.x + i * 0.04f, b.max.y + 0.5f, b.center.z + j * 0.04f);
                    foreach (RaycastHit hit in Physics.RaycastAll(origin, Vector3.down, b.size.y + 1f))
                    {
                        if (!(hit.collider is MeshCollider mc) || !temp.Contains(mc)) continue;
                        float height = hit.point.y - b.min.y;
                        if (height < minHeight || height > maxHeight || hit.normal.y < 0.75f) continue;
                        float dist = new Vector2(i, j).sqrMagnitude;
                        if (dist < bestDist)
                        {
                            bestDist = dist;
                            best = hit.point;
                        }
                    }
                }
            }

            foreach (MeshCollider mc in temp) Object.DestroyImmediate(mc);
            Physics.SyncTransforms();
            return best;
        }

        private static Item GetOrCreateDiaryItem()
        {
            string path = AssetFolder + "/Diary.asset";
            Item item = AssetDatabase.LoadAssetAtPath<Item>(path);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<Item>();
                item.itemName = "Diary";
                item.isStackable = false;
                item.maxStackSize = 1;
                item.keepWhenUsed = true;
                AssetDatabase.CreateAsset(item, path);
            }
            if (item.icon == null)
            {
                item.icon = SaveSprite(MakePaperTexture(128, 128, false), AssetFolder + "/DiaryIcon.png");
                EditorUtility.SetDirty(item);
            }
            AssetDatabase.SaveAssets();
            return item;
        }

        // ---------- Room 7 blood ----------

        [MenuItem("Tools/Manor of Mist/Build Room 7 Blood Stains")]
        public static void BuildBloodStains()
        {
            Transform bed = ManorSetup.FindByPath(Room7BedPath);
            if (bed == null)
            {
                Debug.LogWarning("ManorSceneBuilder: Room_7 GothicBed not found.");
                return;
            }

            GameObject oldGroup = GameObject.Find(BloodGroupName);
            if (oldGroup != null) Undo.DestroyObjectImmediate(oldGroup);

            EnsureFolder();
            Material splat = GetOrCreateBloodMaterial("BloodSplat", 11, false);
            Material splat2 = GetOrCreateBloodMaterial("BloodSplat2", 23, false);
            Material drip = GetOrCreateBloodMaterial("BloodDrip", 37, true);
            Material pool = GetOrCreateBloodMaterial("BloodPool", 51, false);

            var group = new GameObject(BloodGroupName);
            Transform room = ManorSetup.FindByPath(Room7Path);
            if (room != null) group.transform.SetParent(room, false);

            // Bed local space: mattress top y = 0.57, x = -0.98..0.89, z = -1.31..1.23, head board at -Z.
            Vector3 down = Vector3.down;
            Decal(group, bed, splat, new Vector3(0.10f, 0.85f, 0.05f), down, 0.95f, 0.85f, 1.0f, 15f);
            Decal(group, bed, splat2, new Vector3(-0.35f, 0.85f, -0.80f), down, 0.55f, 0.55f, 1.0f, -40f);
            Decal(group, bed, splat2, new Vector3(0.45f, 0.85f, 0.65f), down, 0.45f, 0.40f, 1.0f, 70f);
            Decal(group, bed, splat, new Vector3(-0.55f, 0.85f, 0.35f), down, 0.35f, 0.35f, 1.0f, 130f);
            Decal(group, bed, drip, new Vector3(1.10f, 0.35f, 0.15f), Vector3.left, 0.70f, 0.60f, 0.5f, 0f);   // running down the side
            Decal(group, bed, drip, new Vector3(-0.15f, 1.25f, -0.95f), Vector3.back, 0.65f, 0.55f, 0.6f, 0f); // smear on the head board
            Decal(group, bed, pool, new Vector3(1.35f, 0.15f, 0.20f), down, 0.85f, 0.60f, 0.6f, 25f);        // pool on the floor

            Undo.RegisterCreatedObjectUndo(group, "Build Blood Stains");
            EditorSceneManager.MarkSceneDirty(group.scene);
            Debug.Log("ManorSceneBuilder: blood stains added to the Room_7 bed. Save the scene (Ctrl+S) to keep them.");
        }

        private static void Decal(GameObject group, Transform bed, Material mat, Vector3 localPos, Vector3 localDir,
            float width, float height, float depth, float spin)
        {
            var go = new GameObject("BloodDecal");
            go.transform.SetParent(group.transform, false);
            go.transform.position = bed.TransformPoint(localPos);
            Vector3 up = Mathf.Abs(localDir.y) > 0.9f ? Vector3.forward : Vector3.up;
            go.transform.rotation = bed.rotation * Quaternion.LookRotation(localDir, up) * Quaternion.Euler(0, 0, spin);

            var projector = go.AddComponent<DecalProjector>();
            projector.material = mat;
            projector.size = new Vector3(width, height, depth);
            projector.pivot = Vector3.zero;
            projector.fadeFactor = 1f;
        }

        private static Material GetOrCreateBloodMaterial(string name, int seed, bool drips)
        {
            string path = AssetFolder + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;

            Texture2D tex = SaveTexture(MakeBloodTexture(256, seed, drips), AssetFolder + "/" + name + ".png");

            Material source = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(HandPrintDecalMaterialGuid));
            mat = source != null ? new Material(source) : new Material(Shader.Find("HDRP/Decal"));
            mat.SetTexture("_BaseColorMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_NormalMap")) mat.SetTexture("_NormalMap", null);
            if (mat.HasProperty("_MaskMap")) mat.SetTexture("_MaskMap", null);
            HDMaterial.ValidateMaterial(mat);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        // ---------- Basement clutter ----------

        private const float BasementFloorY = -3f;

        // Rooms of the basement where clutter is scattered (x, z)
        private static readonly Vector2[] ClutterAnchors =
        {
            new Vector2(-10.5f, -21f), new Vector2(-12.8f, -23.8f), new Vector2(-8f, -24f),
            new Vector2(-1f, -20.5f), new Vector2(0.5f, -24f), new Vector2(-9f, -11f), new Vector2(-13.5f, -8f),
        };

        // Keep these spots free: stairs, power box, basement door, hiding spot (x, z, radius)
        private static readonly Vector3[] KeepClear =
        {
            new Vector3(-4.55f, -20.23f, 1.9f), new Vector3(-8.97f, -15.64f, 1.6f),
            new Vector3(-11.9f, -8.05f, 1.4f), new Vector3(-6.52f, -13.29f, 1.3f),
        };

        [MenuItem("Tools/Manor of Mist/Build Basement Clutter")]
        public static void BuildBasementClutter()
        {
            foreach (string oldName in new[] { ClutterGroupName, OldClutterGroupName })
            {
                GameObject old = GameObject.Find(oldName);
                if (old != null) Undo.DestroyObjectImmediate(old);
            }

            var group = new GameObject(ClutterGroupName);
            Transform environment = ManorSetup.FindByPath("Environment/Cellar");
            if (environment != null) group.transform.SetParent(environment, true);
            Physics.SyncTransforms();

            var rng = new System.Random(1234);
            string[] floorProps =
            {
                "cardboard_box", "cardboard_box", "cardboard_box", "cardboard_box", "cardboard_box", "cardboard_box",
                "cardboard_box", "cardboard_box", "cardboard_box", "cardboard_box", "cardboard_box", "cardboard_box",
                "cardboard_box", "cardboard_box", "cardboard_box", "cardboard_box", "cardboard_box", "cardboard_box",
                "wine_bottles_01_bordeaux", "wine_bottles_01_burgundy",
                "brass_pot_a", "brass_pot_b", "wooden_bowl_a", "brass_vase_a", "Carved_Wooden_Elephant",
            };
            string[] smallProps =
            {
                "wine_bottles_01_alsace", "wine_bottles_01_champagne", "brass_goblet_a", "brass_goblet_c",
                "brass_candleholder_b", "carved_wooden_plate", "brass_vase_c",
            };

            var boxes = new List<GameObject>();
            int placed = 0;
            foreach (string name in floorProps)
            {
                GameObject prop = SpawnProp(name, group.transform, rng);
                if (prop == null) continue;
                if (PlaceOnFloor(prop, rng))
                {
                    placed++;
                    if (name == "cardboard_box") boxes.Add(prop);
                }
                else Object.DestroyImmediate(prop);
            }

            // Stack boxes two or three high, and put small things on some of the stacks
            for (int i = 0; i < boxes.Count; i++)
            {
                GameObject top = boxes[i];
                int extraBoxes = i % 4 == 3 ? 0 : (i % 2 == 0 ? 2 : 1);
                for (int k = 0; k < extraBoxes; k++)
                {
                    GameObject box = SpawnProp("cardboard_box", group.transform, rng);
                    if (box == null) break;
                    PlaceOnTop(box, top, rng);
                    top = box;
                    placed++;
                }
                if (i % 3 != 0) continue;
                GameObject small = SpawnProp(smallProps[rng.Next(smallProps.Length)], group.transform, rng);
                if (small == null) continue;
                PlaceOnTop(small, top, rng);
                placed++;
            }

            Undo.RegisterCreatedObjectUndo(group, "Build Basement Clutter");
            EditorSceneManager.MarkSceneDirty(group.scene);
            Debug.Log("ManorSceneBuilder: " + placed + " clutter props placed in the basement. Save the scene (Ctrl+S) to keep them.");
        }

        private static GameObject SpawnProp(string name, Transform parent, System.Random rng)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PropsFolder + name + ".prefab");
            if (prefab == null) return null;
            var prop = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            prop.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            return prop;
        }

        private static bool PlaceOnFloor(GameObject prop, System.Random rng)
        {
            for (int attempt = 0; attempt < 80; attempt++)
            {
                Vector2 anchor = ClutterAnchors[rng.Next(ClutterAnchors.Length)];
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float radius = 0.3f + (float)rng.NextDouble() * 2.6f;
                var p = new Vector3(anchor.x + Mathf.Cos(angle) * radius, 0f, anchor.y + Mathf.Sin(angle) * radius);

                bool blocked = false;
                foreach (Vector3 k in KeepClear)
                    if (new Vector2(p.x - k.x, p.z - k.y).magnitude < k.z) blocked = true;
                if (blocked) continue;

                // Must be standing on the basement floor
                float floorY = BasementFloorY;
                if (Physics.Raycast(new Vector3(p.x, BasementFloorY + 2.5f, p.z), Vector3.down, out RaycastHit floorHit, 3.5f))
                {
                    if (Mathf.Abs(floorHit.point.y - BasementFloorY) > 0.25f) continue; // landed on something else
                    floorY = floorHit.point.y;
                }

                SetOnSurface(prop, new Vector3(p.x, floorY, p.z));
                Bounds b = ManorSetup.GetBounds(prop.transform);

                // Must not overlap walls or other props
                Vector3 half = b.extents * 0.9f;
                half.y = Mathf.Max(half.y - 0.03f, 0.02f);
                if (Physics.CheckBox(b.center + Vector3.up * 0.03f, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;

                // Keep the paths clear: only accept spots close to a wall
                bool nearWall = false;
                Vector3 origin = new Vector3(p.x, floorY + 0.5f, p.z);
                foreach (Vector3 dir in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                    if (Physics.Raycast(origin, dir, b.extents.magnitude + 0.6f, ~0, QueryTriggerInteraction.Ignore)) nearWall = true;
                if (!nearWall) continue;

                AddCollider(prop);
                Physics.SyncTransforms();
                return true;
            }
            return false;
        }

        private static void PlaceOnTop(GameObject prop, GameObject below, System.Random rng)
        {
            Bounds b = ManorSetup.GetBounds(below.transform);
            var jitter = new Vector3(((float)rng.NextDouble() - 0.5f) * b.size.x * 0.18f, 0f, ((float)rng.NextDouble() - 0.5f) * b.size.z * 0.18f);
            SetOnSurface(prop, new Vector3(b.center.x, b.max.y, b.center.z) + jitter);
            AddCollider(prop);
            Physics.SyncTransforms();
        }

        // Moves the prop so its lowest point sits on the given surface point.
        private static void SetOnSurface(GameObject prop, Vector3 surfacePoint)
        {
            prop.transform.position = surfacePoint;
            Bounds b = ManorSetup.GetBounds(prop.transform);
            prop.transform.position += new Vector3(surfacePoint.x - b.center.x, surfacePoint.y - b.min.y + 0.002f, surfacePoint.z - b.center.z);
        }

        private static void AddCollider(GameObject prop)
        {
            if (prop.GetComponentInChildren<Collider>() != null) return;
            Bounds b = ManorSetup.GetBounds(prop.transform);
            var box = prop.AddComponent<BoxCollider>();
            Vector3 scale = prop.transform.lossyScale;
            box.center = prop.transform.InverseTransformPoint(b.center);
            // Approximate: world bounds in the prop's (rotated) space
            Vector3 local = Quaternion.Inverse(prop.transform.rotation) * b.size;
            box.size = new Vector3(Mathf.Abs(local.x / scale.x), Mathf.Abs(local.y / scale.y), Mathf.Abs(local.z / scale.z)) * 0.8f;
        }

        // ---------- Book cover ----------

        private static bool BookHasCover()
        {
            Transform book = ManorSetup.FindByPath(BookPath);
            if (book == null) return true; // nothing to do
            Renderer r = book.GetComponentInChildren<Renderer>();
            return r == null || (r.sharedMaterial != null && r.sharedMaterial.name == "BookCover");
        }

        [MenuItem("Tools/Manor of Mist/Give The Book A Cover")]
        public static void BuildBookCover()
        {
            Transform book = ManorSetup.FindByPath(BookPath);
            if (book == null)
            {
                Debug.LogWarning("ManorSceneBuilder: BOOK/NPC not found.");
                return;
            }
            EnsureFolder();
            Material cover = GetOrCreateTexturedMaterial("BookCover", MakeLeatherTexture(512));
            foreach (Renderer r in book.GetComponentsInChildren<Renderer>())
            {
                Undo.RecordObject(r, "Book Cover");
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = cover;
                r.sharedMaterials = mats;
            }
            EditorSceneManager.MarkSceneDirty(book.gameObject.scene);
            Debug.Log("ManorSceneBuilder: leather cover put on the book. Save the scene (Ctrl+S) to keep it.");
        }

        // Dark red leather with a gold double border and an emblem in the middle
        private static Texture2D MakeLeatherTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            var leather = new Color(0.30f, 0.06f, 0.05f);
            var gold = new Color(0.78f, 0.6f, 0.25f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float grain = Mathf.PerlinNoise(u * 60f, v * 60f) * 0.5f + Mathf.PerlinNoise(u * 9f, v * 9f) * 0.5f;
                    Color c = leather * (0.75f + grain * 0.4f);
                    float edge = Mathf.Min(Mathf.Min(u, 1 - u), Mathf.Min(v, 1 - v));
                    c *= Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(edge * 10f)); // worn darker edges
                    if (Mathf.Abs(edge - 0.06f) < 0.006f || Mathf.Abs(edge - 0.085f) < 0.004f) c = gold * (0.8f + grain * 0.3f);
                    float dx = Mathf.Abs(u - 0.5f), dy = Mathf.Abs(v - 0.5f);
                    float diamond = dx + dy;
                    if (Mathf.Abs(diamond - 0.16f) < 0.008f || diamond < 0.035f) c = gold * (0.8f + grain * 0.3f);
                    float ring = Mathf.Sqrt(dx * dx + dy * dy);
                    if (Mathf.Abs(ring - 0.1f) < 0.005f) c = gold * (0.75f + grain * 0.3f);
                    c.a = 1f;
                    pixels[y * size + x] = c;
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        // ---------- First key ----------

        private static bool KeyIsOnCounter()
        {
            Transform key = ManorSetup.FindByPath(FirstKeyPath);
            Transform cabinet = ManorSetup.FindByPath(Room3CabinetPath);
            if (key == null || cabinet == null) return true; // nothing to do
            Vector3 target = cabinet.TransformPoint(KeyCounterLocal);
            Bounds b = ManorSetup.GetBounds(key);
            return new Vector2(b.center.x - target.x, b.center.z - target.z).magnitude < 0.25f && Mathf.Abs(b.min.y - target.y) < 0.1f;
        }

        [MenuItem("Tools/Manor of Mist/Move First Key To Room 3 Counter")]
        public static void MoveFirstKey()
        {
            Transform key = ManorSetup.FindByPath(FirstKeyPath);
            Transform cabinet = ManorSetup.FindByPath(Room3CabinetPath);
            if (key == null || cabinet == null)
            {
                Debug.LogWarning("ManorSceneBuilder: first key or Room 3 cabinet not found.");
                return;
            }
            Undo.RecordObject(key, "Move First Key");
            Vector3 target = cabinet.TransformPoint(KeyCounterLocal);
            key.position = target;
            Bounds b = ManorSetup.GetBounds(key);
            key.position += new Vector3(target.x - b.center.x, target.y - b.min.y + 0.003f, target.z - b.center.z);
            EditorSceneManager.MarkSceneDirty(key.gameObject.scene);
            Debug.Log("ManorSceneBuilder: first key moved onto the Room 3 cabinet counter. Save the scene (Ctrl+S) to keep it.");
        }

        // ---------- Extra things to explore ----------

        private struct NoteSpec
        {
            public string furniture, title, body, prompt;
            public float minH, maxH;
            public Vector2 offset, size;
        }

        private static readonly NoteSpec[] Notes =
        {
            new NoteSpec
            {
                furniture = "Environment/Interior Environments/Room_1/Furniture/WoodenTable",
                minH = 0.4f, maxH = 1.2f, offset = new Vector2(0.35f, 0.25f), size = new Vector2(0.17f, 0.22f),
                prompt = "按 [E] 查看便條", title = "管家留下的便條",
                body = "給新來的女傭：\n\n" +
                       "晚上十點以後，請不要上二樓。\n" +
                       "最近老爺常常整夜不睡，在走廊上來回走動，嘴裡不知道在對誰說話。\n\n" +
                       "二樓最裡面那個房間的門，無論聽到什麼聲音，都不要打開。\n\n" +
                       "另外，宅邸的電路很舊，要是又跳電了，記得到地下室的配電箱，把總電源扳回去。\n\n" +
                       "—— 管家 留",
            },
            new NoteSpec
            {
                furniture = "Environment/Interior Environments/Room_2/Furniture/GothicCabinet_3",
                minH = 0.5f, maxH = 2.2f, offset = Vector2.zero, size = new Vector2(0.15f, 0.11f),
                prompt = "按 [E] 查看照片", title = "被撕掉一半的全家福（背面）",
                body = "照片的正面被撕去了一半，只剩下背面褪色的字跡：\n\n" +
                       "「1998年 春\n" +
                       "　我們搬進新家了。\n" +
                       "　爸爸、媽媽，還有剛滿四歲的寶貝。\n" +
                       "　要永遠在一起喔！」\n\n" +
                       "字跡旁邊，有人用紅筆反覆塗掉了一個名字。",
            },
            new NoteSpec
            {
                furniture = "Environment/Interior Environments/Room_6/Funitures/Sofa_02_Seat_1",
                minH = 0.25f, maxH = 0.7f, offset = Vector2.zero, size = new Vector2(0.17f, 0.22f),
                prompt = "按 [E] 查看單據", title = "電工的維修單",
                body = "地點：迷霧莊園\n" +
                       "問題：全屋頻繁跳電，原因不明。\n" +
                       "處理：已更換地下室配電箱的保險絲。\n" +
                       "　　　跳電時，只要把配電箱上的總電源開關扳回去即可。\n\n" +
                       "備註：屋主堅持晚上聽得到配電箱裡面「有人在敲」。\n" +
                       "　　　檢查過了，裡面什麼都沒有。\n" +
                       "　　　……建議另請高明。",
            },
            new NoteSpec
            {
                furniture = "Environment/Interior Environments/Room_8/Furniture/Carpet_2x2",
                minH = -0.1f, maxH = 0.3f, offset = new Vector2(0.4f, -0.3f), size = new Vector2(0.17f, 0.22f),
                prompt = "按 [E] 查看紙條", title = "地上皺巴巴的紙條",
                body = "紙上的字歪歪斜斜，越寫越用力，最後幾乎把紙劃破了：\n\n" +
                       "它每天晚上都在這個房間裡。\n" +
                       "不要開燈。\n" +
                       "不要回頭。\n\n" +
                       "不要回頭。\n\n" +
                       "不 要 回 頭",
            },
        };

        [MenuItem("Tools/Manor of Mist/Build Explore Notes")]
        public static void BuildExploreNotes()
        {
            GameObject old = GameObject.Find(NotesGroupName);
            if (old != null) Undo.DestroyObjectImmediate(old);

            EnsureFolder();
            Material paperMat = GetOrCreateTexturedMaterial("DiaryPaper", MakePaperTexture(512, 683, true));
            var group = new GameObject(NotesGroupName);
            GameObject interactables = GameObject.Find("Interactable Objects");
            if (interactables != null) group.transform.SetParent(interactables.transform, false);

            int placed = 0;
            foreach (NoteSpec spec in Notes)
            {
                Transform furniture = ManorSetup.FindByPath(spec.furniture);
                if (furniture == null)
                {
                    Debug.LogWarning("ManorSceneBuilder: furniture not found for note: " + spec.furniture);
                    continue;
                }
                Vector3 surface = FindSurface(furniture, spec.minH, spec.maxH, spec.offset);

                var paper = GameObject.CreatePrimitive(PrimitiveType.Cube);
                paper.name = "Note_" + spec.title;
                paper.transform.SetParent(group.transform, true);
                paper.transform.position = surface + Vector3.up * 0.004f;
                paper.transform.rotation = Quaternion.Euler(0f, furniture.eulerAngles.y + 12f * (placed - 1.5f), 0f);
                paper.transform.localScale = new Vector3(spec.size.x, 0.004f, spec.size.y);
                paper.GetComponent<Renderer>().sharedMaterial = paperMat;
                paper.AddComponent<ReadableNote>().Setup(spec.title, spec.body, spec.prompt);
                placed++;
            }

            Undo.RegisterCreatedObjectUndo(group, "Build Explore Notes");
            EditorSceneManager.MarkSceneDirty(group.scene);
            Debug.Log("ManorSceneBuilder: " + placed + " readable notes placed. Save the scene (Ctrl+S) to keep them.");
        }

        // ---------- Generated textures ----------

        private static Texture2D MakeBloodTexture(int size, int seed, bool drips)
        {
            var rng = new System.Random(seed);
            var blobs = new List<Vector3>(); // x, y, radius (0..1 space)
            blobs.Add(new Vector3(0.5f, drips ? 0.75f : 0.5f, drips ? 0.16f : 0.22f));
            int count = 6 + rng.Next(6);
            for (int i = 0; i < count; i++)
            {
                float a = (float)(rng.NextDouble() * Mathf.PI * 2);
                float d = 0.12f + (float)rng.NextDouble() * 0.25f;
                blobs.Add(new Vector3(0.5f + Mathf.Cos(a) * d, (drips ? 0.75f : 0.5f) + Mathf.Sin(a) * d * (drips ? 0.4f : 1f),
                    0.03f + (float)rng.NextDouble() * 0.08f));
            }
            for (int i = 0; i < 14; i++) // small droplets
            {
                blobs.Add(new Vector3((float)rng.NextDouble() * 0.8f + 0.1f, (float)rng.NextDouble() * 0.8f + 0.1f,
                    0.008f + (float)rng.NextDouble() * 0.018f));
            }
            var dripLines = new List<Vector3>(); // x, length, width
            if (drips)
            {
                for (int i = 0; i < 7; i++)
                    dripLines.Add(new Vector3(0.3f + (float)rng.NextDouble() * 0.4f, 0.25f + (float)rng.NextDouble() * 0.45f,
                        0.008f + (float)rng.NextDouble() * 0.014f));
            }

            float ox = (float)rng.NextDouble() * 50f, oy = (float)rng.NextDouble() * 50f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float field = 0f;
                    foreach (Vector3 b in blobs)
                    {
                        float dx = u - b.x, dy = v - b.y;
                        field += b.z * b.z / (dx * dx + dy * dy + 0.0001f);
                    }
                    foreach (Vector3 d in dripLines)
                    {
                        float top = 0.72f, bottom = top - d.y;
                        if (v < top && v > bottom)
                        {
                            float w = d.z * (0.6f + 0.4f * (v - bottom) / d.y);
                            float dx = Mathf.Abs(u - d.x);
                            if (dx < w) field += 2f * (1f - dx / w);
                        }
                        float tip = (u - d.x) * (u - d.x) + (v - (top - d.y)) * (v - (top - d.y));
                        field += d.z * d.z * 1.6f / (tip + 0.0001f);
                    }
                    float noise = Mathf.PerlinNoise(ox + u * 12f, oy + v * 12f) * 0.6f + Mathf.PerlinNoise(ox + u * 40f, oy + v * 40f) * 0.4f;
                    float value = field * (0.75f + noise * 0.5f);
                    float alpha = Mathf.Clamp01((value - 0.9f) * 3f);
                    float dark = Mathf.Clamp01(value / 6f);
                    Color c = Color.Lerp(new Color(0.42f, 0.02f, 0.02f), new Color(0.16f, 0.0f, 0.01f), dark);
                    c.a = alpha * 0.92f;
                    pixels[y * size + x] = c;
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakePaperTexture(int width, int height, bool withText)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixels = new Color32[width * height];
            var paper = new Color(0.86f, 0.80f, 0.66f);
            var ink = new Color(0.18f, 0.12f, 0.10f);
            var rng = new System.Random(5);
            float lineGap = height / 22f;
            for (int y = 0; y < height; y++)
            {
                int row = Mathf.FloorToInt((height - y) / lineGap);
                float lineLength = 0.55f + (float)(new System.Random(row * 31).NextDouble()) * 0.35f;
                for (int x = 0; x < width; x++)
                {
                    float u = (float)x / width, v = (float)y / height;
                    float n = Mathf.PerlinNoise(u * 6f, v * 6f);
                    Color c = paper * (0.88f + n * 0.14f);
                    float edge = Mathf.Min(Mathf.Min(u, 1 - u), Mathf.Min(v, 1 - v));
                    c *= Mathf.Lerp(0.7f, 1f, Mathf.Clamp01(edge * 12f)); // darker, aged edges

                    if (withText && row >= 2 && row <= 19)
                    {
                        float inLine = ((height - y) % lineGap) / lineGap;
                        bool stroke = inLine > 0.45f && inLine < 0.62f && u > 0.1f && u < 0.1f + lineLength * 0.8f
                                      && Mathf.PerlinNoise(u * 90f, row * 3.1f) > 0.42f;
                        if (stroke) c = Color.Lerp(c, ink, 0.85f);
                    }
                    else if (!withText)
                    {
                        // Icon: a few horizontal scribbles
                        float inLine = (v * 8f) % 1f;
                        if (v > 0.2f && v < 0.8f && u > 0.2f && u < 0.8f && inLine < 0.18f) c = Color.Lerp(c, ink, 0.8f);
                    }
                    c.a = 1f;
                    pixels[y * width + x] = c;
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D SaveTexture(Texture2D tex, string path)
        {
            File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Sprite SaveSprite(Texture2D tex, string path)
        {
            File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Material GetOrCreateTexturedMaterial(string name, Texture2D generated)
        {
            string path = AssetFolder + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;

            Texture2D tex = SaveTexture(generated, AssetFolder + "/" + name + ".png");
            mat = new Material(Shader.Find("HDRP/Lit"));
            mat.SetTexture("_BaseColorMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.15f);
            HDMaterial.ValidateMaterial(mat);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static void EnsureFolder()
        {
            if (!AssetDatabase.IsValidFolder(AssetFolder))
                AssetDatabase.CreateFolder("Assets/MyGame", "Safe");
        }

        private static Item GetOrCreateKillerKey()
        {
            string path = AssetFolder + "/KillerRoomKey.asset";
            Item key = AssetDatabase.LoadAssetAtPath<Item>(path);
            if (key != null) return key;

            key = ScriptableObject.CreateInstance<Item>();
            key.itemName = "Old Key";
            key.isStackable = false;
            key.maxStackSize = 1;
            Item houseKey = AssetDatabase.LoadAssetAtPath<Item>(HouseKeyPath);
            if (houseKey != null) key.icon = houseKey.icon;
            AssetDatabase.CreateAsset(key, path);
            AssetDatabase.SaveAssets();
            return key;
        }

        private static Material GetOrCreateMaterial(string name, Color color, float metallic, float smoothness)
        {
            string path = AssetFolder + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;

            mat = new Material(Shader.Find("HDRP/Lit"));
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            HDMaterial.ValidateMaterial(mat);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }
    }
}
