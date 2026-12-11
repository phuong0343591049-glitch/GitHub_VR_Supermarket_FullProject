#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace VRSupermarket.EditorTools
{
    /// <summary>
    /// Trình tự động dựng hoàn chỉnh toàn bộ Scene "VRSupermarketScene":
    /// - Kiến trúc siêu thị hiện đại 9 phân khu + hệ thống đèn trần ấm áp hài hòa.
    /// - XR Origin + 2 Controller Trái/Phải + TeleportationArea + Teleport Anchors.
    /// - 16 mặt hàng (hơn 70 hộp sản phẩm thực tế sắp xếp khoa học trên các dãy kệ).
    /// - Xe đẩy Giỏ hàng tương tác vật lý + chống tính trùng + màn hình thông minh.
    /// - Quầy Thanh Toán + Máy quét mã vạch Laser + Nhân viên thu ngân + Khu vực Xuất Hóa Đơn.
    /// - Toàn bộ 9 màn hình giao diện VR TextMeshPro gắn kết sự kiện Persistent Listener chuẩn xác.
    /// </summary>
    [InitializeOnLoad]
    public static class VRSupermarketSceneBuilder
    {
        private const string ScenePath = "Assets/_VRSupermarket/Scenes/VRSupermarketScene.unity";
        private const string AutoBuildFlagPath = "ProjectSettings/VRSupermarketAutoBuilt_v3.flag";
        private const string BuildReportPath = "Logs/VRSupermarketBuildReport.json";

        static VRSupermarketSceneBuilder()
        {
            EditorApplication.delayCall += RunAutoBuildOnceIfNeeded;
        }

        private static void RunAutoBuildOnceIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += RunAutoBuildOnceIfNeeded;
                return;
            }

            if (File.Exists(AutoBuildFlagPath) && File.Exists(ScenePath))
            {
                return;
            }

            BuildCompleteVRSupermarketProject();
        }

        [MenuItem("VR Supermarket/1. Tự Động Xây Dựng Toàn Bộ Game (Rebuild All)", priority = 1)]
        public static void BuildCompleteVRSupermarketProject()
        {
            try
            {
                Debug.Log("[VR Supermarket] Bắt đầu tự động khởi tạo toàn bộ tài nguyên và Scene VR Supermarket...");

                // QUAN TRỌNG: Tạo Scene mới TRƯỚC KHI nạp/tạo tài nguyên để tránh NewScene gọi UnloadUnusedAssets làm rỗng tham chiếu Prefab!
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                ConfigureEnvironmentLighting();

                // Tạo Font tiếng Việt & 16 sản phẩm (ProductData + Prefab 3D) sau khi Scene mới đã mở
                TMP_FontAsset vnFont = VRSupermarketAssetGenerator.GetOrCreateVietnameseFont();
                List<ProductData> allProducts = VRSupermarketAssetGenerator.GenerateAll16Products(vnFont);

                // 3. Khởi tạo Hệ thống Quản lý trung tâm (Core Managers)
                GameObject managersRoot = new GameObject("--- CORE MANAGERS ---");
                GameManager gameManager = new GameObject("GameManager").AddComponent<GameManager>();
                gameManager.transform.SetParent(managersRoot.transform);

                SoundManager soundManager = new GameObject("SoundManager").AddComponent<SoundManager>();
                soundManager.transform.SetParent(managersRoot.transform);
                AssignGeneratedAudioClips(soundManager);

                ShoppingManager shoppingManager = new GameObject("ShoppingManager").AddComponent<ShoppingManager>();
                shoppingManager.transform.SetParent(managersRoot.transform);
                shoppingManager.productCatalog = new List<ProductData>(allProducts);

                MissionManager missionManager = new GameObject("MissionManager").AddComponent<MissionManager>();
                missionManager.transform.SetParent(managersRoot.transform);
                missionManager.missionCompleteVFX = CreateCelebrationParticles(managersRoot.transform);

                UIManager uiManager = new GameObject("UIManager").AddComponent<UIManager>();
                uiManager.transform.SetParent(managersRoot.transform);
                uiManager.vietnameseFont = vnFont;

                // 4. Thiết lập Hệ thống Tương tác XR (XR Interaction Manager + EventSystem + XR Origin)
                GameObject xrSystemRoot = new GameObject("--- XR PLAYER & INPUT ---");
                XRInteractionManager xrInteractionManager = new GameObject("XR Interaction Manager").AddComponent<XRInteractionManager>();
                xrInteractionManager.transform.SetParent(xrSystemRoot.transform);

                CreateVREventSystem(xrSystemRoot.transform);
                PlayerVRController playerVR = SetupXROriginPlayer(xrSystemRoot.transform, uiManager, vnFont);

                // 5. Xây dựng Không gian Siêu thị 3D hiện đại (9 Khu vực đầy đủ)
                GameObject supermarketRoot = new GameObject("--- SUPERMARKET 3D ENVIRONMENT ---");
                BuildSupermarketBuildingAndEntrance(supermarketRoot.transform, xrInteractionManager, vnFont);
                BuildAllShelvesAndStockProducts(supermarketRoot.transform, allProducts, shoppingManager, vnFont);

                // 6. Xây dựng Giỏ đựng hàng thông minh (Shopping Cart + Màn hình Shopping List & Shopping Cart)
                ShoppingCart shoppingCart = BuildInteractiveShoppingCart(
                    supermarketRoot.transform, xrInteractionManager, uiManager, vnFont);

                // 7. Xây dựng Quầy Thanh Toán + Khu vực Xuất Hóa Đơn + Màn hình Checkout, Invoice, Victory
                CheckoutManager checkoutManager = BuildCheckoutAndInvoiceZone(
                    supermarketRoot.transform, uiManager, gameManager, vnFont);

                // 8. Xây dựng Kiosk Sảnh Chính (Main Menu + Start Game + Instructions) & Pause Menu VR
                BuildEntranceKioskScreens(supermarketRoot.transform, uiManager, gameManager, vnFont);
                BuildFloatingPauseMenu(supermarketRoot.transform, uiManager, gameManager, shoppingCart, vnFont);

                // 9. Đồng bộ danh sách sản phẩm trên kệ
                shoppingManager.RefreshSceneProductList();

                // 10. Lưu Scene & Cấu hình Build Settings
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                RegisterSceneInBuildSettings(ScenePath);

                File.WriteAllText(AutoBuildFlagPath, DateTime.Now.ToString("O"));
                WriteVerificationReport(allProducts.Count, shoppingManager.SceneProducts.Count);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Debug.Log($"[VR Supermarket] HOÀN TẤT THÀNH CÔNG! Đã tạo {allProducts.Count} loại sản phẩm, {shoppingManager.SceneProducts.Count} vật thể trên kệ và lưu Scene tại {ScenePath}.");
            }
            catch (Exception ex)
            {
                Debug.LogError("[VR Supermarket] Lỗi trong quá trình tự động dựng Scene: " + ex);
                File.WriteAllText(BuildReportPath, "{\"status\":\"error\",\"message\":\"" + ex.Message.Replace("\"", "'") + "\"}");
            }
        }

        [MenuItem("VR Supermarket/2. Chạy Demo Ngay Trong Unity (Play Demo)", priority = 2)]
        public static void PlayDemoImmediately()
        {
            if (!File.Exists(ScenePath) || !File.Exists(AutoBuildFlagPath))
            {
                BuildCompleteVRSupermarketProject();
            }
            else if (SceneManager.GetActiveScene().path != ScenePath)
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            EditorApplication.isPlaying = true;
        }

        [MenuItem("VR Supermarket/3. Xuất File .EXE Ra Thư Mục Demo_Build", priority = 3)]
        public static void BuildStandaloneWindowsExe()
        {
            if (!File.Exists(ScenePath) || !File.Exists(AutoBuildFlagPath))
            {
                BuildCompleteVRSupermarketProject();
            }

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string parentFolder = Directory.GetParent(projectRoot).FullName;
            string buildDir = Path.Combine(parentFolder, "Demo_Build");
            Directory.CreateDirectory(buildDir);
            string exePath = Path.Combine(buildDir, "VR_Supermarket.exe");

            BuildPlayerOptions opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            var report = BuildPipeline.BuildPlayer(opts);
            if (report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                Debug.Log("[VR Supermarket] Đã xuất thành công file chạy Demo tại: " + exePath);
                EditorUtility.RevealInFinder(exePath);
            }
            else
            {
                Debug.LogError("[VR Supermarket] Xuất file .EXE không thành công: " + report.summary.result);
            }
        }

        private static void ConfigureEnvironmentLighting()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.78f, 0.84f, 0.92f);
            RenderSettings.ambientEquatorColor = new Color(0.68f, 0.72f, 0.78f);
            RenderSettings.ambientGroundColor = new Color(0.45f, 0.46f, 0.50f);

            GameObject sunObj = new GameObject("Directional Light (Sun)");
            Light sun = sunObj.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.97f, 0.92f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sunObj.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
        }

        private static void AssignGeneratedAudioClips(SoundManager sm)
        {
            sm.bgmSupermarket = AssetDatabase.LoadAssetAtPath<AudioClip>(VRSupermarketAssetGenerator.AudioFolder + "/bgm_supermarket.wav");
            sm.sfxGrabProduct = AssetDatabase.LoadAssetAtPath<AudioClip>(VRSupermarketAssetGenerator.AudioFolder + "/sfx_grab.wav");
            sm.sfxAddToCart = AssetDatabase.LoadAssetAtPath<AudioClip>(VRSupermarketAssetGenerator.AudioFolder + "/sfx_cart_add.wav");
            sm.sfxBarcodeScanner = AssetDatabase.LoadAssetAtPath<AudioClip>(VRSupermarketAssetGenerator.AudioFolder + "/sfx_barcode_beep.wav");
            sm.sfxCheckoutSuccess = AssetDatabase.LoadAssetAtPath<AudioClip>(VRSupermarketAssetGenerator.AudioFolder + "/sfx_checkout_success.wav");
            sm.sfxMissionComplete = AssetDatabase.LoadAssetAtPath<AudioClip>(VRSupermarketAssetGenerator.AudioFolder + "/sfx_mission_complete.wav");
            EditorUtility.SetDirty(sm);
        }

        private static void CreateVREventSystem(Transform parent)
        {
            GameObject esObj = new GameObject("EventSystem");
            esObj.transform.SetParent(parent, false);
            esObj.AddComponent<EventSystem>();
            // XRUIInputModule hỗ trợ đồng thời Tia Laser tay cầm VR và Chuột máy tính
            esObj.AddComponent<XRUIInputModule>();
        }

        private static PlayerVRController SetupXROriginPlayer(Transform parent, UIManager uiManager, TMP_FontAsset vnFont)
        {
            GameObject xrPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Samples/XR Interaction Toolkit/3.1.2/Starter Assets/Prefabs/XR Origin (XR Rig).prefab");

            GameObject playerObj;
            if (xrPrefab != null)
            {
                playerObj = (GameObject)PrefabUtility.InstantiatePrefab(xrPrefab, parent);
                playerObj.name = "XR Origin (Player VR)";
            }
            else
            {
                playerObj = new GameObject("XR Origin (Player VR)");
                playerObj.transform.SetParent(parent, false);
                var origin = playerObj.AddComponent<Unity.XR.CoreUtils.XROrigin>();
                GameObject offset = new GameObject("Camera Offset");
                offset.transform.SetParent(playerObj.transform, false);
                offset.transform.localPosition = new Vector3(0f, 1.62f, 0f);
                origin.CameraFloorOffsetObject = offset;
                GameObject camObj = new GameObject("Main Camera");
                camObj.tag = "MainCamera";
                camObj.transform.SetParent(offset.transform, false);
                Camera cam = camObj.AddComponent<Camera>();
                camObj.AddComponent<AudioListener>();
                origin.Camera = cam;
            }

            // Đặt người chơi ngay sảnh Cửa ra vào nhìn thẳng vào siêu thị
            playerObj.transform.SetPositionAndRotation(new Vector3(0f, 0f, -8.8f), Quaternion.identity);

            Camera mainCam = playerObj.GetComponentInChildren<Camera>(true);
            if (mainCam != null)
            {
                mainCam.tag = "MainCamera";
                mainCam.nearClipPlane = 0.05f;

                // Gắn thanh thông báo Toast nổi nhẹ nhàng phía trên tầm nhìn Camera
                Canvas hudToastCanvas = CreateWorldCanvas("PlayerToastHUD", mainCam.transform,
                    new Vector3(0f, 0.24f, 1.25f), Quaternion.identity, new Vector2(680f, 110f), 0.0011f);
                // Xóa GraphicRaycaster trên Toast để không bao giờ chắn tia ngắm VR
                GraphicRaycaster gr = hudToastCanvas.GetComponent<GraphicRaycaster>();
                if (gr != null) UnityEngine.Object.DestroyImmediate(gr);
                TrackedDeviceGraphicRaycaster tgr = hudToastCanvas.GetComponent<TrackedDeviceGraphicRaycaster>();
                if (tgr != null) UnityEngine.Object.DestroyImmediate(tgr);

                GameObject toastBg = CreatePanel(hudToastCanvas.transform, "ToastBanner",
                    Vector2.zero, new Vector2(660f, 96f), new Color(0.06f, 0.14f, 0.24f, 0.92f));
                TMP_Text toastTxt = CreateTMP(toastBg.transform, "ToastText",
                    "Chào mừng đến với VR SUPERMARKET!", 22, FontStyles.Bold, Color.white,
                    Vector2.zero, new Vector2(630f, 84f), TextAlignmentOptions.Center, vnFont);

                uiManager.toastBannerObject = toastBg;
                uiManager.toastBannerText = toastTxt;
                toastBg.SetActive(false);
            }

            PlayerVRController ctrl = playerObj.AddComponent<PlayerVRController>();
            ctrl.AutoDiscoverXRComponents();
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        // =====================================================================
        // XÂY DỰNG KIẾN TRÚC SIÊU THỊ HIỆN ĐẠI & CỬA RA VÀO (ZONES 1 & TELEPORT)
        // =====================================================================
        private static void BuildSupermarketBuildingAndEntrance(
            Transform root,
            XRInteractionManager xrManager,
            TMP_FontAsset vnFont)
        {
            GameObject archRoot = new GameObject("01_Architecture_And_Entrance");
            archRoot.transform.SetParent(root, false);

            Material floorMat = VRSupermarketAssetGenerator.GetOrCreateURPMaterial("Mat_SupermarketFloor", new Color(0.88f, 0.90f, 0.93f), 0.72f, 0.05f);
            Material aisleMat = VRSupermarketAssetGenerator.GetOrCreateURPMaterial("Mat_AisleCarpet", new Color(0.76f, 0.83f, 0.90f), 0.55f, 0.02f);
            Material wallMat = VRSupermarketAssetGenerator.GetOrCreateURPMaterial("Mat_SupermarketWall", new Color(0.95f, 0.96f, 0.98f), 0.30f, 0.0f);
            Material ceilingMat = VRSupermarketAssetGenerator.GetOrCreateURPMaterial("Mat_Ceiling", new Color(0.92f, 0.93f, 0.95f), 0.2f, 0f);
            Material brandBlueMat = VRSupermarketAssetGenerator.GetOrCreateURPMaterial("Mat_BrandHeaderBlue", new Color(0.07f, 0.36f, 0.75f), 0.6f, 0.1f);
            Material metalFrameMat = VRSupermarketAssetGenerator.GetOrCreateURPMaterial("Mat_AluminumFrame", new Color(0.24f, 0.28f, 0.34f), 0.8f, 0.6f);
            Material glassDoorMat = VRSupermarketAssetGenerator.GetOrCreateGlassMaterial("Mat_EntranceGlass", new Color(0.65f, 0.88f, 0.98f, 0.32f));
            Material lightPanelMat = VRSupermarketAssetGenerator.GetOrCreateURPMaterial(
                "Mat_CeilingLED", Color.white, 0.9f, 0f, true, new Color(1.4f, 1.4f, 1.35f));

            // Mặt sàn chính tích hợp TeleportationArea cho di chuyển dịch chuyển VR
            GameObject mainFloor = CreateBox("MainTiledFloor", archRoot.transform,
                new Vector3(0f, -0.1f, 0.5f), new Vector3(24f, 0.2f, 24f), floorMat, keepCollider: true);

            TeleportationArea tpArea = mainFloor.AddComponent<TeleportationArea>();
            tpArea.interactionManager = xrManager;
            tpArea.colliders.Clear();
            tpArea.colliders.Add(mainFloor.GetComponent<Collider>());

            // Đường dẫn lối đi trung tâm (trang trí tạo chiều sâu)
            CreateBox("CenterWalkwayStrip", archRoot.transform,
                new Vector3(0f, 0.003f, -1.0f), new Vector3(2.8f, 0.005f, 18f), aisleMat, keepCollider: false);

            // Trần siêu thị & Hệ thống đèn LED âm trần + Point Lights sáng đẹp
            CreateBox("Ceiling", archRoot.transform,
                new Vector3(0f, 4.65f, 0.5f), new Vector3(24f, 0.15f, 24f), ceilingMat, keepCollider: false);

            float[] lightX = { -6.5f, 0f, 6.5f };
            float[] lightZ = { -6.0f, 0.5f, 7.0f };
            for (int ix = 0; ix < lightX.Length; ix++)
            {
                for (int iz = 0; iz < lightZ.Length; iz++)
                {
                    Vector3 lPos = new Vector3(lightX[ix], 4.54f, lightZ[iz]);
                    CreateBox($"LED_Panel_{ix}_{iz}", archRoot.transform, lPos, new Vector3(2.2f, 0.05f, 0.7f), lightPanelMat, keepCollider: false);

                    GameObject ptObj = new GameObject($"PointLight_{ix}_{iz}");
                    ptObj.transform.SetParent(archRoot.transform, false);
                    ptObj.transform.position = lPos + Vector3.down * 0.35f;
                    Light pt = ptObj.AddComponent<Light>();
                    pt.type = LightType.Point;
                    pt.range = 13.5f;
                    pt.intensity = 0.85f;
                    pt.color = new Color(1.0f, 0.98f, 0.94f);
                }
            }

            // 4 Bức tường bao quanh (Bắc, Đông, Tây, và Nam có Cửa Kính Ra Vào)
            CreateBox("NorthWall", archRoot.transform, new Vector3(0f, 2.3f, 11.5f), new Vector3(24f, 4.6f, 0.25f), wallMat, true);
            CreateBox("WestWall", archRoot.transform, new Vector3(-12f, 2.3f, 0.5f), new Vector3(0.25f, 4.6f, 24f), wallMat, true);
            CreateBox("EastWall", archRoot.transform, new Vector3(12f, 2.3f, 0.5f), new Vector3(0.25f, 4.6f, 24f), wallMat, true);

            // Dải viền xanh thương hiệu trên tường Bắc
            CreateBox("NorthBrandStripe", archRoot.transform, new Vector3(0f, 3.85f, 11.35f), new Vector3(23.6f, 0.85f, 0.06f), brandBlueMat, false);
            Create3DSignText(archRoot.transform, "NorthBrandTitle",
                "VR SUPERMARKET — SIÊU THỊ MUA SẮM THỰC TẾ ẢO",
                new Vector3(0f, 3.85f, 11.30f), Quaternion.Euler(0f, 180f, 0f), 0.42f, Color.white, new Vector2(18f, 0.8f), vnFont);

            // KHU VỰC 1: CỬA RA VÀO SIÊU THỊ (South Entrance Wall Z = -10.8)
            GameObject entranceGroup = new GameObject("Zone1_SupermarketEntrance");
            entranceGroup.transform.SetParent(archRoot.transform, false);

            CreateBox("SouthWall_Left", entranceGroup.transform, new Vector3(-7.2f, 2.3f, -10.8f), new Vector3(9.6f, 4.6f, 0.25f), wallMat, true);
            CreateBox("SouthWall_Right", entranceGroup.transform, new Vector3(7.2f, 2.3f, -10.8f), new Vector3(9.6f, 4.6f, 0.25f), wallMat, true);
            CreateBox("EntranceTopHeader", entranceGroup.transform, new Vector3(0f, 3.75f, -10.8f), new Vector3(4.8f, 1.7f, 0.30f), brandBlueMat, true);

            // Cửa kính trượt hai cánh đang mở đón khách + Khung nhôm hiện đại
            CreateBox("GlassDoor_LeftFixed", entranceGroup.transform, new Vector3(-1.8f, 1.45f, -10.8f), new Vector3(1.1f, 2.9f, 0.06f), glassDoorMat, true);
            CreateBox("GlassDoor_RightFixed", entranceGroup.transform, new Vector3(1.8f, 1.45f, -10.8f), new Vector3(1.1f, 2.9f, 0.06f), glassDoorMat, true);
            CreateBox("DoorFrame_LeftPillar", entranceGroup.transform, new Vector3(-1.22f, 1.45f, -10.8f), new Vector3(0.08f, 2.9f, 0.14f), metalFrameMat, false);
            CreateBox("DoorFrame_RightPillar", entranceGroup.transform, new Vector3(1.22f, 1.45f, -10.8f), new Vector3(0.08f, 2.9f, 0.14f), metalFrameMat, false);

            // Bảng chào mừng ngay phía trên Cửa Ra Vào nhìn từ bên trong & ngoài
            Create3DSignText(entranceGroup.transform, "EntranceSignInside",
                "CỬA RA VÀO SIÊU THỊ  •  XIN KÍNH CHÀO QUÝ KHÁCH",
                new Vector3(0f, 3.55f, -10.62f), Quaternion.identity, 0.28f, Color.white, new Vector2(4.6f, 0.9f), vnFont);
        }

        // =====================================================================
        // XÂY DỰNG CÁC DÃY KỆ HÀNG & 4 PHÂN KHU (ZONES 2, 3, 4, 5, 6)
        // =====================================================================
        private static void BuildAllShelvesAndStockProducts(
            Transform root,
            List<ProductData> catalog,
            ShoppingManager shoppingMgr,
            TMP_FontAsset vnFont)
        {
            GameObject shelvesRoot = new GameObject("02_Shelves_And_ProductZones");
            shelvesRoot.transform.SetParent(root, false);

            Dictionary<string, ProductData> byId = new Dictionary<string, ProductData>();
            for (int i = 0; i < catalog.Count; i++)
            {
                ProductData pd = catalog[i];
                if (pd != null && !string.IsNullOrEmpty(pd.productId))
                {
                    byId[pd.productId] = pd;
                }
            }

            // Đảm bảo nạp trực tiếp từ AssetDatabase nếu thiếu bất kỳ mã nào
            string[] allCodes =
            {
                "SP001","SP002","SP003","SP004","SP005","SP006","SP007","SP008",
                "SP009","SP010","SP011","SP012","SP013","SP014","SP015","SP016"
            };
            for (int i = 0; i < allCodes.Length; i++)
            {
                string code = allCodes[i];
                if (!byId.ContainsKey(code) || byId[code] == null)
                {
                    ProductData loaded = AssetDatabase.LoadAssetAtPath<ProductData>(
                        $"{VRSupermarketAssetGenerator.DataProductsFolder}/{code}.asset");
                    if (loaded != null) byId[code] = loaded;
                }
            }

            // KHU VỰC 2: KHU THỰC PHẨM (Màu Xanh Lá Tươi Mát - 2 kệ lớn bên trái, xếp 2 hàng trước-sau đầy ắp)
            Color foodColor = new Color(0.10f, 0.62f, 0.32f);
            GameObject shelfFood1 = BuildModernShelfGondola(shelvesRoot.transform, "Shelf_Zone2_ThucPham_A",
                new Vector3(-6.2f, 0f, -1.8f), Quaternion.Euler(0f, 90f, 0f),
                "KHU VỰC THỰC PHẨM (Gạo • Dầu ăn • Sữa • Trứng • Bánh mì • Mì)", foodColor, vnFont);
            StockShelfTier(shelfFood1.transform, 0, byId["SP007"], 4, -0.92f, 0.28f, shoppingMgr, twoDepthRows: true);
            StockShelfTier(shelfFood1.transform, 0, byId["SP008"], 4, 0.22f, 0.24f, shoppingMgr, twoDepthRows: true);
            StockShelfTier(shelfFood1.transform, 1, byId["SP001"], 5, -0.95f, 0.21f, shoppingMgr, twoDepthRows: true);
            StockShelfTier(shelfFood1.transform, 1, byId["SP009"], 3, 0.25f, 0.32f, shoppingMgr, twoDepthRows: true);
            StockShelfTier(shelfFood1.transform, 2, byId["SP010"], 4, -0.92f, 0.26f, shoppingMgr, twoDepthRows: true);
            StockShelfTier(shelfFood1.transform, 2, byId["SP005"], 5, 0.16f, 0.21f, shoppingMgr, twoDepthRows: true);
            AddShelfPriceLabels(shelfFood1.transform, vnFont,
                "Gạo ST25: 55.000đ  |  Dầu Ăn 1L: 42.000đ",
                "Sữa Tươi 1L: 32.000đ  |  Trứng Gà Vỉ: 35.000đ",
                "Bánh Mì Sandwich: 22.000đ  |  Mì Tôm: 5.000đ");

            GameObject shelfFood2 = BuildModernShelfGondola(shelvesRoot.transform, "Shelf_Zone2_TraiCayTuoi",
                new Vector3(-6.2f, 0f, 3.2f), Quaternion.Euler(0f, 90f, 0f),
                "QUẦY TRÁI CÂY TƯƠI SẠCH (Táo Đỏ Mỹ • Cam Sành)", new Color(0.16f, 0.70f, 0.24f), vnFont);
            StockShelfTier(shelfFood2.transform, 0, byId["SP011"], 8, -0.88f, 0.24f, shoppingMgr, twoDepthRows: true);
            StockShelfTier(shelfFood2.transform, 1, byId["SP012"], 8, -0.88f, 0.24f, shoppingMgr, twoDepthRows: true);
            StockShelfTier(shelfFood2.transform, 2, byId["SP001"], 6, -0.78f, 0.30f, shoppingMgr, twoDepthRows: true);
            AddShelfPriceLabels(shelfFood2.transform, vnFont,
                "Táo Đỏ Mỹ Nhập Khẩu: 15.000đ / Trái",
                "Cam Sành Tươi Mọng: 12.000đ / Trái",
                "Sữa Tươi Tiệt Trùng 1L: 32.000đ / Hộp");

            // KHU VỰC 3: KHU ĐỒ UỐNG (Màu Xanh Dương Mát Lạnh - Quay mặt về lối đi trung tâm & cửa vào)
            GameObject shelfDrinks = BuildModernShelfGondola(shelvesRoot.transform, "Shelf_Zone3_DoUong",
                new Vector3(-2.2f, 0f, 1.2f), Quaternion.Euler(0f, 0f, 0f),
                "KHU VỰC ĐỒ UỐNG GIẢI KHÁT (Nước Suối • Nước Ngọt • Nước Cam)", new Color(0.05f, 0.52f, 0.85f), vnFont);
            StockShelfTier(shelfDrinks.transform, 0, byId["SP002"], 8, -0.90f, 0.25f, shoppingMgr, twoDepthRows: true);
            StockShelfTier(shelfDrinks.transform, 1, byId["SP003"], 8, -0.90f, 0.25f, shoppingMgr, twoDepthRows: true);
            StockShelfTier(shelfDrinks.transform, 2, byId["SP016"], 7, -0.85f, 0.27f, shoppingMgr, twoDepthRows: true);
            AddShelfPriceLabels(shelfDrinks.transform, vnFont,
                "Nước Suối Tinh Khiết 500ml: 6.000đ",
                "Nước Ngọt Cola Lon 330ml: 12.000đ",
                "Nước Cam Ép Nguyên Chất 1L: 38.000đ");

            // KHU VỰC 4: KHU BÁNH KẸO (Màu Cam Hồng Năng Động)
            GameObject shelfSnacks = BuildModernShelfGondola(shelvesRoot.transform, "Shelf_Zone4_BanhKeo",
                new Vector3(2.2f, 0f, 1.2f), Quaternion.Euler(0f, 0f, 0f),
                "KHU VỰC BÁNH KẸO (Bánh Quy Bơ • Kẹo Trái Cây)", new Color(0.90f, 0.36f, 0.14f), vnFont);
            StockShelfTier(shelfSnacks.transform, 0, byId["SP004"], 6, -0.85f, 0.33f, shoppingMgr, twoDepthRows: true);
            StockShelfTier(shelfSnacks.transform, 1, byId["SP006"], 8, -0.90f, 0.25f, shoppingMgr, twoDepthRows: true);
            StockShelfTier(shelfSnacks.transform, 2, byId["SP005"], 7, -0.85f, 0.27f, shoppingMgr, twoDepthRows: true);
            AddShelfPriceLabels(shelfSnacks.transform, vnFont,
                "Bánh Quy Bơ Đan Mạch: 45.000đ / Hộp",
                "Kẹo Trái Cây Tổng Hợp: 18.000đ / Gói",
                "Mì Ăn Liền Tôm Chua Cay: 5.000đ / Gói");

            // KHU VỰC 5: KHU ĐỒ GIA DỤNG (Màu Tím Hiện Đại - Kệ bên phải)
            GameObject shelfHome = BuildModernShelfGondola(shelvesRoot.transform, "Shelf_Zone5_DoGiaDung",
                new Vector3(6.2f, 0f, 1.0f), Quaternion.Euler(0f, -90f, 0f),
                "KHU VỰC ĐỒ GIA DỤNG (Xà Phòng • Dầu Gội • Kem Đánh Răng)", new Color(0.48f, 0.24f, 0.78f), vnFont);
            StockShelfTier(shelfHome.transform, 0, byId["SP014"], 7, -0.85f, 0.27f, shoppingMgr, twoDepthRows: true);
            StockShelfTier(shelfHome.transform, 1, byId["SP013"], 8, -0.88f, 0.25f, shoppingMgr, twoDepthRows: true);
            StockShelfTier(shelfHome.transform, 2, byId["SP015"], 6, -0.82f, 0.32f, shoppingMgr, twoDepthRows: true);
            AddShelfPriceLabels(shelfHome.transform, vnFont,
                "Dầu Gội Thảo Dược: 78.000đ / Chai",
                "Xà Phòng Kháng Khuẩn: 16.000đ / Bánh",
                "Kem Đánh Răng Trắng Sáng: 28.000đ / Hộp");

            // BÀN ĐẢO TRƯNG BÀY TRUNG TÂM NGAY SẢNH VÀO (Giúp người chơi vừa vào game thấy ngay sản phẩm trước mặt!)
            BuildCenterIslandDisplay(shelvesRoot.transform, byId, shoppingMgr, vnFont);
        }

        private static GameObject BuildModernShelfGondola(
            Transform parent,
            string name,
            Vector3 worldPos,
            Quaternion worldRot,
            string bannerTitle,
            Color zoneAccentColor,
            TMP_FontAsset vnFont)
        {
            GameObject shelf = new GameObject(name);
            shelf.transform.SetParent(parent, false);
            shelf.transform.SetPositionAndRotation(worldPos, worldRot);

            Material frameMat = VRSupermarketAssetGenerator.GetOrCreateURPMaterial("Mat_ShelfDarkSteel", new Color(0.18f, 0.21f, 0.26f), 0.65f, 0.45f);
            Material boardMat = VRSupermarketAssetGenerator.GetOrCreateURPMaterial("Mat_ShelfWhiteBoard", new Color(0.95f, 0.96f, 0.98f), 0.50f, 0.05f);
            Material headerMat = VRSupermarketAssetGenerator.GetOrCreateURPMaterial("Mat_Header_" + name, zoneAccentColor, 0.55f, 0.08f);

            // Tấm lưng kệ & 2 cột trụ bên
            CreateBox("BackPanel", shelf.transform, new Vector3(0f, 1.05f, 0.24f), new Vector3(2.35f, 2.1f, 0.06f), frameMat, true);
            CreateBox("SidePost_L", shelf.transform, new Vector3(-1.18f, 1.05f, 0f), new Vector3(0.05f, 2.1f, 0.54f), frameMat, true);
            CreateBox("SidePost_R", shelf.transform, new Vector3(1.18f, 1.05f, 0f), new Vector3(0.05f, 2.1f, 0.54f), frameMat, true);

            // 3 tầng mâm kệ vừa tầm tay VR (0.45m, 0.92m, 1.38m)
            float[] tierHeights = { 0.45f, 0.92f, 1.38f };
            for (int t = 0; t < tierHeights.Length; t++)
            {
                float y = tierHeights[t];
                CreateBox($"TierBoard_{t}", shelf.transform, new Vector3(0f, y, -0.02f), new Vector3(2.32f, 0.04f, 0.50f), boardMat, true);
                // Nẹp màu báo giá phía trước mâm kệ
                CreateBox($"PriceRail_{t}", shelf.transform, new Vector3(0f, y - 0.015f, -0.275f), new Vector3(2.32f, 0.032f, 0.015f), headerMat, false);
            }

            // Bảng hiệu phân khu nổi bật trên đỉnh kệ (nhìn rõ cả mặt trước và sau)
            CreateBox("ZoneTopSignBoard", shelf.transform, new Vector3(0f, 2.26f, 0.05f), new Vector3(2.42f, 0.36f, 0.10f), headerMat, false);
            Create3DSignText(shelf.transform, "ZoneSignFront", bannerTitle,
                new Vector3(0f, 2.26f, -0.01f), Quaternion.identity, 0.145f, Color.white, new Vector2(2.32f, 0.32f), vnFont);
            Create3DSignText(shelf.transform, "ZoneSignBack", bannerTitle,
                new Vector3(0f, 2.26f, 0.11f), Quaternion.Euler(0f, 180f, 0f), 0.145f, Color.white, new Vector2(2.32f, 0.32f), vnFont);

            return shelf;
        }

        private static void BuildCenterIslandDisplay(
            Transform parent,
            Dictionary<string, ProductData> byId,
            ShoppingManager shoppingMgr,
            TMP_FontAsset vnFont)
        {
            GameObject island = new GameObject("Island_FeaturedProducts_Center");
            island.transform.SetParent(parent, false);
            island.transform.position = new Vector3(0.15f, 0f, -3.4f);

            Material baseMat = VRSupermarketAssetGenerator.GetOrCreateURPMaterial("Mat_IslandWood", new Color(0.85f, 0.68f, 0.46f), 0.55f, 0.05f);
            Material topMat = VRSupermarketAssetGenerator.GetOrCreateURPMaterial("Mat_IslandWhiteTop", new Color(0.96f, 0.97f, 0.99f), 0.70f, 0.05f);
            Material promoRed = VRSupermarketAssetGenerator.GetOrCreateURPMaterial("Mat_PromoBannerRed", new Color(0.86f, 0.18f, 0.22f), 0.6f, 0.05f);

            CreateBox("IslandBase", island.transform, new Vector3(0f, 0.38f, 0f), new Vector3(2.1f, 0.76f, 1.15f), baseMat, true);
            CreateBox("IslandTop", island.transform, new Vector3(0f, 0.78f, 0f), new Vector3(2.22f, 0.05f, 1.25f), topMat, true);
            CreateBox("IslandRiser", island.transform, new Vector3(0f, 0.92f, 0.18f), new Vector3(1.85f, 0.22f, 0.48f), topMat, true);

            // Cột bảng hiệu Quầy Nổi Bật
            CreateBox("SignPole", island.transform, new Vector3(0f, 1.45f, 0.38f), new Vector3(0.05f, 1.05f, 0.05f), topMat, false);
            CreateBox("PromoSignBoard", island.transform, new Vector3(0f, 1.92f, 0.38f), new Vector3(1.85f, 0.30f, 0.06f), promoRed, false);
            Create3DSignText(island.transform, "PromoSignFront", "QUẦY HÀNG NỔI BẬT HÔM NAY",
                new Vector3(0f, 1.92f, 0.34f), Quaternion.identity, 0.15f, Color.white, new Vector2(1.78f, 0.26f), vnFont);

            // Trưng bày các sản phẩm nổi bật ngay tầm tay ở sảnh vào
            SpawnSingleItemOnSurface(island.transform, byId["SP001"], new Vector3(-0.78f, 0.81f, -0.28f), shoppingMgr);
            SpawnSingleItemOnSurface(island.transform, byId["SP001"], new Vector3(-0.56f, 0.81f, -0.28f), shoppingMgr);
            SpawnSingleItemOnSurface(island.transform, byId["SP003"], new Vector3(-0.28f, 0.81f, -0.28f), shoppingMgr);
            SpawnSingleItemOnSurface(island.transform, byId["SP003"], new Vector3(-0.10f, 0.81f, -0.28f), shoppingMgr);
            SpawnSingleItemOnSurface(island.transform, byId["SP004"], new Vector3(0.22f, 0.81f, -0.28f), shoppingMgr);
            SpawnSingleItemOnSurface(island.transform, byId["SP006"], new Vector3(0.54f, 0.81f, -0.28f), shoppingMgr);
            SpawnSingleItemOnSurface(island.transform, byId["SP015"], new Vector3(0.82f, 0.81f, -0.28f), shoppingMgr);

            // Bậc cao phía sau của bàn đảo
            SpawnSingleItemOnSurface(island.transform, byId["SP007"], new Vector3(-0.68f, 1.04f, 0.18f), shoppingMgr);
            SpawnSingleItemOnSurface(island.transform, byId["SP008"], new Vector3(-0.36f, 1.04f, 0.18f), shoppingMgr);
            SpawnSingleItemOnSurface(island.transform, byId["SP016"], new Vector3(-0.06f, 1.04f, 0.18f), shoppingMgr);
            SpawnSingleItemOnSurface(island.transform, byId["SP014"], new Vector3(0.26f, 1.04f, 0.18f), shoppingMgr);
            SpawnSingleItemOnSurface(island.transform, byId["SP010"], new Vector3(0.60f, 1.04f, 0.18f), shoppingMgr);
        }

        private static void AddShelfPriceLabels(Transform shelfTransform, TMP_FontAsset vnFont, string tier0Label, string tier1Label, string tier2Label)
        {
            string[] labels = { tier0Label, tier1Label, tier2Label };
            float[] tierHeights = { 0.435f, 0.905f, 1.365f };
            for (int t = 0; t < 3; t++)
            {
                Create3DSignText(shelfTransform, $"TierPriceText_{t}", labels[t],
                    new Vector3(0f, tierHeights[t], -0.286f), Quaternion.identity, 0.085f, Color.white, new Vector2(2.25f, 0.04f), vnFont);
            }
        }

        private static void SpawnSingleItemOnSurface(
            Transform surfaceParent,
            ProductData data,
            Vector3 localPos,
            ShoppingManager shoppingMgr)
        {
            if (data == null) return;
            GameObject prefabToSpawn = data.productPrefab != null
                ? data.productPrefab
                : AssetDatabase.LoadAssetAtPath<GameObject>($"{VRSupermarketAssetGenerator.PrefabsProductsFolder}/Product_{data.productId}.prefab");
            if (prefabToSpawn == null) return;

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabToSpawn, surfaceParent);
            if (instance == null)
            {
                instance = UnityEngine.Object.Instantiate(prefabToSpawn, surfaceParent);
            }

            instance.name = $"{data.productId}_{data.productName}_Island";
            instance.transform.localPosition = localPos;
            instance.transform.localRotation = Quaternion.identity;

            ProductInteraction pi = instance.GetComponent<ProductInteraction>();
            if (pi != null)
            {
                pi.productData = data;
                pi.OverrideShelfSpawnPoint(instance.transform.position, instance.transform.rotation, surfaceParent);
                shoppingMgr.RegisterSceneProduct(pi);
                EditorUtility.SetDirty(pi);
            }
        }

        private static void StockShelfTier(
            Transform shelfTransform,
            int tierIndex,
            ProductData data,
            int count,
            float startLocalX,
            float spacingX,
            ShoppingManager shoppingMgr,
            bool twoDepthRows = false)
        {
            if (data == null)
            {
                return;
            }

            GameObject prefabToSpawn = data.productPrefab;
            if (prefabToSpawn == null)
            {
                prefabToSpawn = AssetDatabase.LoadAssetAtPath<GameObject>(
                    $"{VRSupermarketAssetGenerator.PrefabsProductsFolder}/Product_{data.productId}.prefab");
            }

            if (prefabToSpawn == null)
            {
                return;
            }

            float[] tierTopY = { 0.478f, 0.948f, 1.408f };
            float y = tierTopY[Mathf.Clamp(tierIndex, 0, tierTopY.Length - 1)];
            float[] depthOffsets = twoDepthRows ? new[] { -0.13f, 0.05f } : new[] { -0.08f };

            for (int row = 0; row < depthOffsets.Length; row++)
            {
                for (int i = 0; i < count; i++)
                {
                    GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabToSpawn, shelfTransform);
                    if (instance == null)
                    {
                        instance = UnityEngine.Object.Instantiate(prefabToSpawn, shelfTransform);
                    }

                    instance.name = $"{data.productId}_{data.productName}_T{tierIndex}_R{row}_{i + 1}";

                    Vector3 localPos = new Vector3(startLocalX + i * spacingX, y, depthOffsets[row]);
                    instance.transform.localPosition = localPos;
                    instance.transform.localRotation = Quaternion.identity;

                    ProductInteraction pi = instance.GetComponent<ProductInteraction>();
                    if (pi != null)
                    {
                        pi.productData = data;
                        pi.OverrideShelfSpawnPoint(instance.transform.position, instance.transform.rotation, shelfTransform);
                        shoppingMgr.RegisterSceneProduct(pi);
                        EditorUtility.SetDirty(pi);
                    }
                }
            }
        }

        // =====================================================================
        // KHU VỰC 7: GIỎ ĐỰNG HÀNG / XE ĐẨY THÔNG MINH & UI (SCREENS 4 & 5)
        // =====================================================================
        private static ShoppingCart BuildInteractiveShoppingCart(
            Transform root,
            XRInteractionManager xrManager,
            UIManager uiManager,
            TMP_FontAsset vnFont)
        {
            GameObject cartRoot = new GameObject("03_Zone7_ShoppingCart_Trolley");
            cartRoot.transform.SetParent(root, false);
            cartRoot.transform.SetPositionAndRotation(new Vector3(1.25f, 0f, -6.9f), Quaternion.Euler(0f, -15f, 0f));

            Material steelMat = VRSupermarketAssetGenerator.GetOrCreateURPMaterial("Mat_CartChrome", new Color(0.76f, 0.80f, 0.86f), 0.85f, 0.70f);
            Material handleRedMat = VRSupermarketAssetGenerator.GetOrCreateURPMaterial("Mat_CartRedHandle", new Color(0.88f, 0.18f, 0.20f), 0.65f, 0.1f);
            Material wheelMat = VRSupermarketAssetGenerator.GetOrCreateURPMaterial("Mat_CartWheel", new Color(0.15f, 0.16f, 0.18f), 0.4f, 0.1f);
            Material meshGlassMat = VRSupermarketAssetGenerator.GetOrCreateGlassMaterial("Mat_CartWireSide", new Color(0.75f, 0.86f, 0.96f, 0.28f));

            // Khung gầm & 4 bánh xe
            CreateBox("BaseFrame", cartRoot.transform, new Vector3(0f, 0.18f, 0f), new Vector3(0.60f, 0.04f, 0.82f), steelMat, true);
            Vector3[] wheelOffsets =
            {
                new Vector3(-0.26f, 0.07f, -0.35f),
                new Vector3(0.26f, 0.07f, -0.35f),
                new Vector3(-0.26f, 0.07f, 0.35f),
                new Vector3(0.26f, 0.07f, 0.35f)
            };
            for (int i = 0; i < wheelOffsets.Length; i++)
            {
                GameObject w = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                w.name = $"Wheel_{i + 1}";
                w.transform.SetParent(cartRoot.transform, false);
                w.transform.localPosition = wheelOffsets[i];
                w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                w.transform.localScale = new Vector3(0.14f, 0.025f, 0.14f);
                UnityEngine.Object.DestroyImmediate(w.GetComponent<Collider>());
                w.GetComponent<Renderer>().sharedMaterial = wheelMat;
            }

            // Lòng giỏ vật lý (Đáy + 4 thành giữ sản phẩm không rơi ra ngoài)
            CreateBox("BasketBottom", cartRoot.transform, new Vector3(0f, 0.44f, 0.04f), new Vector3(0.62f, 0.03f, 0.78f), steelMat, true);
            CreateBox("BasketWall_Left", cartRoot.transform, new Vector3(-0.31f, 0.68f, 0.04f), new Vector3(0.025f, 0.46f, 0.78f), meshGlassMat, true);
            CreateBox("BasketWall_Right", cartRoot.transform, new Vector3(0.31f, 0.68f, 0.04f), new Vector3(0.025f, 0.46f, 0.78f), meshGlassMat, true);
            CreateBox("BasketWall_Front", cartRoot.transform, new Vector3(0f, 0.68f, 0.43f), new Vector3(0.62f, 0.46f, 0.025f), meshGlassMat, true);
            CreateBox("BasketWall_Back", cartRoot.transform, new Vector3(0f, 0.68f, -0.35f), new Vector3(0.62f, 0.46f, 0.025f), meshGlassMat, true);

            // Tay nắm đẩy xe màu đỏ nổi bật + hỗ trợ kéo xe đẩy bằng tay VR
            CreateBox("HandleStrut_L", cartRoot.transform, new Vector3(-0.28f, 0.82f, -0.44f), new Vector3(0.035f, 0.42f, 0.04f), steelMat, false);
            CreateBox("HandleStrut_R", cartRoot.transform, new Vector3(0.28f, 0.82f, -0.44f), new Vector3(0.035f, 0.42f, 0.04f), steelMat, false);
            CreateBox("RedPushHandle", cartRoot.transform, new Vector3(0f, 0.98f, -0.48f), new Vector3(0.62f, 0.045f, 0.045f), handleRedMat, true);

            Rigidbody cartRb = cartRoot.AddComponent<Rigidbody>();
            cartRb.mass = 12f;
            cartRb.drag = 6f;
            cartRb.angularDrag = 8f;
            cartRb.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

            XRGrabInteractable cartGrab = cartRoot.AddComponent<XRGrabInteractable>();
            cartGrab.interactionManager = xrManager;
            cartGrab.useDynamicAttach = true;
            cartGrab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            cartGrab.throwOnDetach = false;

            // Vùng Trigger lòng giỏ hàng gắn ShoppingCart.cs (Chống tính trùng)
            GameObject triggerObj = new GameObject("BasketTriggerZone");
            triggerObj.transform.SetParent(cartRoot.transform, false);
            triggerObj.transform.localPosition = new Vector3(0f, 0.70f, 0.04f);

            BoxCollider triggerCol = triggerObj.AddComponent<BoxCollider>();
            triggerCol.isTrigger = true;
            triggerCol.size = new Vector3(0.56f, 0.50f, 0.72f);

            ShoppingCart cartScript = triggerObj.AddComponent<ShoppingCart>();
            cartScript.ConfigureReferences(cartRoot.transform, triggerCol);

            // Bảng điều khiển Màn hình Kép gắn phía trước xe đẩy quay mặt về phía người chơi:
            // Bên Trái: Screen 4 (Shopping List) | Bên Phải: Screen 5 (Shopping Cart)
            Canvas cartConsoleCanvas = CreateWorldCanvas("CartDualConsoleCanvas", cartRoot.transform,
                new Vector3(0f, 1.30f, 0.46f), Quaternion.Euler(14f, 0f, 0f), new Vector2(1140f, 520f), 0.00105f);

            // --- MÀN HÌNH 4: SHOPPING LIST ---
            GameObject listPanel = CreatePanel(cartConsoleCanvas.transform, "Screen4_ShoppingListPanel",
                new Vector2(-285f, 0f), new Vector2(545f, 500f), new Color(0.07f, 0.13f, 0.22f, 0.96f));
            CreateTMP(listPanel.transform, "Title", "DANH SÁCH MUA SẮM", 25, FontStyles.Bold,
                new Color(0.35f, 0.85f, 1f), new Vector2(0f, 212f), new Vector2(510f, 42f), TextAlignmentOptions.Center, vnFont);
            TMP_Text timerTxt = CreateTMP(listPanel.transform, "TimerText", "Thời gian: 00:00  |  Điểm tích lũy: 0", 17, FontStyles.Normal,
                new Color(0.82f, 0.90f, 0.98f), new Vector2(0f, 174f), new Vector2(510f, 30f), TextAlignmentOptions.Center, vnFont);
            TMP_Text listContent = CreateTMP(listPanel.transform, "MissionItemsText", "Đang tải nhiệm vụ...", 19, FontStyles.Normal,
                Color.white, new Vector2(0f, -8f), new Vector2(505f, 305f), TextAlignmentOptions.TopLeft, vnFont);

            Button toggleFollowBtn = CreateButton(listPanel.transform, "BtnToggleAutoFollow",
                "CHẾ ĐỘ XE TỰ ĐI THEO: BẬT / TẮT", new Vector2(0f, -206f), new Vector2(460f, 50f),
                new Color(0.14f, 0.46f, 0.78f), vnFont, 18);
            // Cho phép xe tự đi theo hoặc gọi lại gần bằng phím C / nút B
            UnityEventTools.AddVoidPersistentListener(toggleFollowBtn.onClick, cartScript.SummonCartToPlayer);

            uiManager.shoppingListPanel = listPanel;
            uiManager.shoppingListContentText = listContent;
            uiManager.shoppingListTimerText = timerTxt;

            // --- MÀN HÌNH 5: SHOPPING CART ---
            GameObject cartPanel = CreatePanel(cartConsoleCanvas.transform, "Screen5_ShoppingCartPanel",
                new Vector2(285f, 0f), new Vector2(545f, 500f), new Color(0.08f, 0.16f, 0.26f, 0.96f));
            CreateTMP(cartPanel.transform, "Title", "GIỎ HÀNG CỦA BẠN", 25, FontStyles.Bold,
                new Color(0.30f, 0.95f, 0.58f), new Vector2(0f, 212f), new Vector2(510f, 42f), TextAlignmentOptions.Center, vnFont);

            GameObject rowsRoot = new GameObject("CartRowsContainer", typeof(RectTransform), typeof(VerticalLayoutGroup));
            rowsRoot.transform.SetParent(cartPanel.transform, false);
            RectTransform rowsRect = rowsRoot.GetComponent<RectTransform>();
            rowsRect.anchoredPosition = new Vector2(0f, 15f);
            rowsRect.sizeDelta = new Vector2(525f, 320f);
            VerticalLayoutGroup vlg = rowsRoot.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;
            vlg.childForceExpandHeight = false;

            TMP_Text emptyHint = CreateTMP(cartPanel.transform, "EmptyCartHint",
                "Giỏ hàng đang trống.\nHãy cầm sản phẩm từ kệ thả vào lòng giỏ!", 19, FontStyles.Italic,
                new Color(0.68f, 0.76f, 0.86f), new Vector2(0f, 20f), new Vector2(490f, 120f), TextAlignmentOptions.Center, vnFont);

            TMP_Text cartTotalTxt = CreateTMP(cartPanel.transform, "CartTotalSummary",
                "Số lượng: 0 món   |   Tổng cộng: 0 đ", 21, FontStyles.Bold,
                Color.white, new Vector2(0f, -202f), new Vector2(515f, 54f), TextAlignmentOptions.Center, vnFont);

            uiManager.shoppingCartPanel = cartPanel;
            uiManager.cartRowsContainer = rowsRoot.transform;
            uiManager.cartEmptyHintText = emptyHint;
            uiManager.cartTotalSummaryText = cartTotalTxt;

            EditorUtility.SetDirty(cartScript);
            return cartScript;
        }

        // =====================================================================
        // KHU VỰC 8 & 9: QUẦY THANH TOÁN & KHU VỰC XUẤT HÓA ĐƠN (SCREENS 6, 7, 8)
        // =====================================================================
        private static CheckoutManager BuildCheckoutAndInvoiceZone(
            Transform root,
            UIManager uiManager,
            GameManager gameManager,
            TMP_FontAsset vnFont)
        {
            GameObject zoneRoot = new GameObject("04_Zone8_Checkout_And_Zone9_Invoice");
            zoneRoot.transform.SetParent(root, false);

            Material counterMat = VRSupermarketAssetGenerator.GetOrCreateURPMaterial("Mat_CheckoutDesk", new Color(0.16f, 0.22f, 0.30f), 0.6f, 0.2f);
            Material topMat = VRSupermarketAssetGenerator.GetOrCreateURPMaterial("Mat_CounterTop", new Color(0.92f, 0.94f, 0.96f), 0.8f, 0.1f);
            Material beltMat = VRSupermarketAssetGenerator.GetOrCreateURPMaterial("Mat_ConveyorBelt", new Color(0.10f, 0.11f, 0.13f), 0.35f, 0.1f);
            Material laserRedMat = VRSupermarketAssetGenerator.GetOrCreateURPMaterial(
                "Mat_ScannerLaser", new Color(1f, 0.15f, 0.15f), 0.9f, 0f, true, new Color(2.2f, 0.2f, 0.2f));
            Material cashierApronMat = VRSupermarketAssetGenerator.GetOrCreateURPMaterial("Mat_CashierApron", new Color(0.10f, 0.58f, 0.36f), 0.4f, 0f);
            Material skinMat = VRSupermarketAssetGenerator.GetOrCreateURPMaterial("Mat_CashierSkin", new Color(0.96f, 0.80f, 0.68f), 0.3f, 0f);
            Material paperMat = VRSupermarketAssetGenerator.GetOrCreateURPMaterial("Mat_ReceiptPaper", new Color(0.99f, 0.99f, 0.95f), 0.2f, 0f);

            // --- KHU VỰC 8: QUẦY THANH TOÁN (X = 2.6, Z = 8.0) ---
            GameObject checkoutDesk = new GameObject("Zone8_CheckoutCounter");
            checkoutDesk.transform.SetParent(zoneRoot.transform, false);
            checkoutDesk.transform.position = new Vector3(2.6f, 0f, 8.0f);

            CreateBox("CounterBody", checkoutDesk.transform, new Vector3(0f, 0.48f, 0f), new Vector3(3.2f, 0.96f, 0.95f), counterMat, true);
            CreateBox("CounterTop", checkoutDesk.transform, new Vector3(0f, 0.98f, 0f), new Vector3(3.3f, 0.05f, 1.02f), topMat, true);
            CreateBox("ConveyorBelt", checkoutDesk.transform, new Vector3(-0.55f, 1.015f, 0f), new Vector3(1.75f, 0.03f, 0.56f), beltMat, false);

            // Cổng máy quét mã vạch Laser
            CreateBox("BarcodeArch_L", checkoutDesk.transform, new Vector3(0.55f, 1.18f, -0.26f), new Vector3(0.05f, 0.36f, 0.05f), topMat, false);
            CreateBox("BarcodeArch_R", checkoutDesk.transform, new Vector3(0.55f, 1.18f, 0.26f), new Vector3(0.05f, 0.36f, 0.05f), topMat, false);
            GameObject scannerBar = CreateBox("BarcodeArch_TopLaser", checkoutDesk.transform, new Vector3(0.55f, 1.35f, 0f), new Vector3(0.07f, 0.05f, 0.58f), laserRedMat, false);

            GameObject scanLightObj = new GameObject("ScannerLaserLight");
            scanLightObj.transform.SetParent(checkoutDesk.transform, false);
            scanLightObj.transform.localPosition = new Vector3(0.55f, 1.28f, 0f);
            Light scanLight = scanLightObj.AddComponent<Light>();
            scanLight.type = LightType.Point;
            scanLight.color = new Color(1f, 0.2f, 0.2f);
            scanLight.range = 2.0f;
            scanLight.intensity = 1.2f;

            // Mô hình nhân viên thu ngân thân thiện đứng sau quầy
            GameObject cashierNPC = new GameObject("CashierStaffModel");
            cashierNPC.transform.SetParent(checkoutDesk.transform, false);
            cashierNPC.transform.localPosition = new Vector3(0.65f, 0f, 1.05f);
            CreateBox("Torso", cashierNPC.transform, new Vector3(0f, 1.12f, 0f), new Vector3(0.42f, 0.65f, 0.24f), cashierApronMat, false);
            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            head.transform.SetParent(cashierNPC.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            head.transform.localScale = new Vector3(0.26f, 0.28f, 0.26f);
            UnityEngine.Object.DestroyImmediate(head.GetComponent<Collider>());
            head.GetComponent<Renderer>().sharedMaterial = skinMat;

            // Bảng hiệu treo Quầy Thanh Toán
            CreateBox("CheckoutSignBoard", checkoutDesk.transform, new Vector3(0f, 3.05f, 0f), new Vector3(3.2f, 0.44f, 0.10f), cashierApronMat, false);
            Create3DSignText(checkoutDesk.transform, "CheckoutOverheadText",
                "QUẦY THANH TOÁN  •  CASHIER", new Vector3(0f, 3.05f, -0.06f),
                Quaternion.identity, 0.22f, Color.white, new Vector2(3.0f, 0.4f), vnFont);

            // Trigger Zone Quầy Thanh Toán
            GameObject checkoutTriggerObj = new GameObject("CheckoutZoneTrigger");
            checkoutTriggerObj.transform.SetParent(checkoutDesk.transform, false);
            checkoutTriggerObj.transform.localPosition = new Vector3(0f, 1.1f, -1.55f);
            BoxCollider chkTrigger = checkoutTriggerObj.AddComponent<BoxCollider>();
            chkTrigger.isTrigger = true;
            chkTrigger.size = new Vector3(4.2f, 2.4f, 3.2f);

            CheckoutManager checkoutMgr = checkoutTriggerObj.AddComponent<CheckoutManager>();

            // --- MÀN HÌNH 6: CHECKOUT POS SCREEN ---
            Canvas checkoutCanvas = CreateWorldCanvas("Screen6_CheckoutPOSCanvas", checkoutDesk.transform,
                new Vector3(0f, 1.88f, 0.35f), Quaternion.Euler(0f, 180f, 0f), new Vector2(920f, 580f), 0.00145f);
            // Xoay mặt hướng về phía người chơi đứng ở Z < 8 (tức mặt trước hướng -Z => localRotation = identity!)
            checkoutCanvas.transform.localRotation = Quaternion.identity;

            GameObject chkPanel = CreatePanel(checkoutCanvas.transform, "CheckoutPOSPanel",
                Vector2.zero, new Vector2(900f, 560f), new Color(0.06f, 0.11f, 0.19f, 0.97f));
            CreateTMP(chkPanel.transform, "Header", "HỆ THỐNG THU NGÂN TỰ ĐỘNG - QUẦY SỐ 01", 26, FontStyles.Bold,
                new Color(0.38f, 0.92f, 0.65f), new Vector2(0f, 240f), new Vector2(860f, 44f), TextAlignmentOptions.Center, vnFont);

            TMP_Text chkTable = CreateTMP(chkPanel.transform, "ItemsTable",
                "Chưa có sản phẩm.", 18, FontStyles.Normal, Color.white,
                new Vector2(0f, 58f), new Vector2(850f, 285f), TextAlignmentOptions.TopLeft, vnFont);

            TMP_Text chkTotal = CreateTMP(chkPanel.transform, "TotalBillText",
                "TỔNG HÓA ĐƠN: 0 đ", 23, FontStyles.Bold, Color.white,
                new Vector2(-165f, -135f), new Vector2(510f, 75f), TextAlignmentOptions.MidlineLeft, vnFont);

            TMP_Text chkStatus = CreateTMP(chkPanel.transform, "StatusBanner",
                "Đưa giỏ hàng lại gần quầy và bấm 'XÁC NHẬN THANH TOÁN'.", 19, FontStyles.Italic,
                new Color(0.55f, 0.88f, 1f), new Vector2(0f, -242f), new Vector2(860f, 38f), TextAlignmentOptions.Center, vnFont);

            Button btnScan = CreateButton(chkPanel.transform, "BtnScanBarcode",
                "QUÉT MÃ VẠCH", new Vector2(265f, -112f), new Vector2(310f, 52f),
                new Color(0.14f, 0.48f, 0.82f), vnFont, 20);
            UnityEventTools.AddVoidPersistentListener(btnScan.onClick, checkoutMgr.TriggerBarcodeScanPreview);

            Button btnPay = CreateButton(chkPanel.transform, "BtnConfirmPayment",
                "XÁC NHẬN THANH TOÁN", new Vector2(265f, -176f), new Vector2(310f, 58f),
                new Color(0.12f, 0.68f, 0.34f), vnFont, 21);
            UnityEventTools.AddVoidPersistentListener(btnPay.onClick, checkoutMgr.ConfirmCheckoutPayment);

            uiManager.checkoutPanel = chkPanel;
            uiManager.checkoutItemsTableText = chkTable;
            uiManager.checkoutTotalBillText = chkTotal;
            uiManager.checkoutStatusBannerText = chkStatus;

            // --- KHU VỰC 9: KHU VỰC XUẤT HÓA ĐƠN (X = -2.6, Z = 8.0) ---
            GameObject invoiceStation = new GameObject("Zone9_InvoiceStation");
            invoiceStation.transform.SetParent(zoneRoot.transform, false);
            invoiceStation.transform.position = new Vector3(-2.6f, 0f, 8.0f);

            CreateBox("InvoicePedestal", invoiceStation.transform, new Vector3(0f, 0.50f, 0f), new Vector3(1.6f, 1.0f, 0.75f), counterMat, true);
            CreateBox("ReceiptPrinterBox", invoiceStation.transform, new Vector3(0f, 1.12f, -0.10f), new Vector3(0.42f, 0.24f, 0.36f), topMat, true);

            CreateBox("InvoiceOverheadBoard", invoiceStation.transform, new Vector3(0f, 3.05f, 0f), new Vector3(2.8f, 0.44f, 0.10f),
                VRSupermarketAssetGenerator.GetOrCreateURPMaterial("Mat_InvoiceSignBlue", new Color(0.09f, 0.44f, 0.78f)), false);
            Create3DSignText(invoiceStation.transform, "InvoiceOverheadText",
                "KHU VỰC XUẤT HÓA ĐƠN", new Vector3(0f, 3.05f, -0.06f),
                Quaternion.identity, 0.22f, Color.white, new Vector2(2.6f, 0.4f), vnFont);

            // Phiếu hóa đơn giấy 3D cầm nắm được bằng tay VR xuất ra trên máy in!
            GameObject receiptTicket3D = CreateBox("PrintedReceipt3D", invoiceStation.transform,
                new Vector3(0f, 1.32f, -0.10f), new Vector3(0.18f, 0.012f, 0.26f), paperMat, true);
            Rigidbody ticketRb = receiptTicket3D.AddComponent<Rigidbody>();
            ticketRb.mass = 0.05f;
            ticketRb.isKinematic = true;
            XRGrabInteractable ticketGrab = receiptTicket3D.AddComponent<XRGrabInteractable>();
            ticketGrab.useDynamicAttach = true;

            GameObject ticketLabelObj = new GameObject("Ticket3DText");
            ticketLabelObj.transform.SetParent(receiptTicket3D.transform, false);
            ticketLabelObj.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            ticketLabelObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            TextMeshPro ticketTmp = ticketLabelObj.AddComponent<TextMeshPro>();
            if (vnFont != null) ticketTmp.font = vnFont;
            ticketTmp.fontSize = 0.16f;
            ticketTmp.color = Color.black;
            ticketTmp.alignment = TextAlignmentOptions.Center;
            ticketTmp.rectTransform.sizeDelta = new Vector2(0.16f, 0.24f);
            ticketTmp.text = "HÓA ĐƠN VR SUPERMARKET";

            checkoutMgr.ConfigureCheckoutVisuals(scanLight, scannerBar.GetComponent<Renderer>(), receiptTicket3D, ticketTmp);

            // --- MÀN HÌNH 7: INVOICE SCREEN ---
            Canvas invoiceCanvas = CreateWorldCanvas("Screen7_InvoiceCanvas", invoiceStation.transform,
                new Vector3(0f, 1.88f, 0.28f), Quaternion.identity, new Vector2(780f, 560f), 0.00145f);
            GameObject invPanel = CreatePanel(invoiceCanvas.transform, "InvoiceReceiptPanel",
                Vector2.zero, new Vector2(760f, 540f), new Color(0.96f, 0.97f, 0.99f, 0.98f));

            TMP_Text invHeader = CreateTMP(invPanel.transform, "InvoiceHeader",
                "<b>HÓA ĐƠN BÁN LẺ - VR SUPERMARKET</b>\nChưa phát sinh giao dịch", 22, FontStyles.Normal,
                new Color(0.08f, 0.14f, 0.24f), new Vector2(0f, 212f), new Vector2(710f, 72f), TextAlignmentOptions.Center, vnFont);

            TMP_Text invDetails = CreateTMP(invPanel.transform, "InvoiceLines",
                "Hãy thanh toán tại Quầy Thu Ngân bên cạnh để nhận hóa đơn.", 18, FontStyles.Normal,
                new Color(0.12f, 0.18f, 0.28f), new Vector2(0f, 28f), new Vector2(700f, 270f), TextAlignmentOptions.TopLeft, vnFont);

            TMP_Text invTotal = CreateTMP(invPanel.transform, "InvoiceTotal",
                "ĐÃ THANH TOÁN: 0 đ", 22, FontStyles.Bold,
                new Color(0.08f, 0.52f, 0.22f), new Vector2(0f, -142f), new Vector2(700f, 48f), TextAlignmentOptions.Center, vnFont);

            Button btnToVictory = CreateButton(invPanel.transform, "BtnViewScoreVictory",
                "XEM ĐIỂM THƯỞNG & ĐÁNH GIÁ NHIỆM VỤ", new Vector2(-165f, -218f), new Vector2(390f, 54f),
                new Color(0.10f, 0.52f, 0.85f), vnFont, 18);
            UnityEventTools.AddVoidPersistentListener(btnToVictory.onClick, gameManager.OpenVictoryScreen);

            Button btnNewOrderFromInv = CreateButton(invPanel.transform, "BtnNewOrder",
                "MUA ĐƠN MỚI", new Vector2(215f, -218f), new Vector2(280f, 54f),
                new Color(0.14f, 0.65f, 0.34f), vnFont, 18);
            UnityEventTools.AddIntPersistentListener(btnNewOrderFromInv.onClick, gameManager.StartShoppingSession, 5);

            uiManager.invoicePanel = invPanel;
            uiManager.invoiceHeaderText = invHeader;
            uiManager.invoiceDetailsText = invDetails;
            uiManager.invoiceTotalPaidText = invTotal;

            // --- MÀN HÌNH 8: VICTORY SCREEN (Đặt trang trọng ở trung tâm khu Thanh toán / Xuất hóa đơn) ---
            Canvas victoryCanvas = CreateWorldCanvas("Screen8_VictoryCanvas", zoneRoot.transform,
                new Vector3(0f, 2.05f, 6.6f), Quaternion.identity, new Vector2(860f, 540f), 0.00145f);
            GameObject vicPanel = CreatePanel(victoryCanvas.transform, "VictoryPanel",
                Vector2.zero, new Vector2(840f, 520f), new Color(0.06f, 0.14f, 0.24f, 0.98f));

            CreateTMP(vicPanel.transform, "Title", "HOÀN THÀNH ĐƠN HÀNG MUA SẮM!", 28, FontStyles.Bold,
                new Color(0.30f, 0.96f, 0.58f), new Vector2(0f, 215f), new Vector2(800f, 46f), TextAlignmentOptions.Center, vnFont);

            TMP_Text vicRank = CreateTMP(vicPanel.transform, "RankTitle", "HẠNG S - XUẤT SẮC", 32, FontStyles.Bold,
                new Color(1f, 0.86f, 0.25f), new Vector2(0f, 158f), new Vector2(780f, 50f), TextAlignmentOptions.Center, vnFont);

            TMP_Text vicDetails = CreateTMP(vicPanel.transform, "ScoreBreakdown",
                "Chi tiết kết quả nhiệm vụ...", 20, FontStyles.Normal,
                Color.white, new Vector2(0f, -6f), new Vector2(770f, 255f), TextAlignmentOptions.MidlineLeft, vnFont);

            Button btnPlayAgain = CreateButton(vicPanel.transform, "BtnRestart",
                "CHƠI LẠI ĐƠN HÀNG MỚI", new Vector2(-190f, -205f), new Vector2(340f, 58f),
                new Color(0.12f, 0.66f, 0.36f), vnFont, 20);
            UnityEventTools.AddVoidPersistentListener(btnPlayAgain.onClick, gameManager.RestartGame);

            Button btnBackMenu = CreateButton(vicPanel.transform, "BtnMainMenu",
                "VỀ MÀN HÌNH CHÍNH", new Vector2(190f, -205f), new Vector2(340f, 58f),
                new Color(0.22f, 0.42f, 0.72f), vnFont, 20);
            UnityEventTools.AddVoidPersistentListener(btnBackMenu.onClick, gameManager.EnterMainMenuState);

            uiManager.victoryPanel = vicPanel;
            uiManager.victoryRankText = vicRank;
            uiManager.victoryScoreDetailsText = vicDetails;
            vicPanel.SetActive(false);

            EditorUtility.SetDirty(checkoutMgr);
            return checkoutMgr;
        }

        // =====================================================================
        // MÀN HÌNH 1, 2, 3: KIOSK SẢNH CHÍNH & MÀN HÌNH 9: PAUSE MENU
        // =====================================================================
        private static void BuildEntranceKioskScreens(
            Transform root,
            UIManager uiManager,
            GameManager gameManager,
            TMP_FontAsset vnFont)
        {
            GameObject kioskObj = new GameObject("05_EntranceWelcomeKiosk_Screens_1_2_3");
            kioskObj.transform.SetParent(root, false);
            kioskObj.transform.SetPositionAndRotation(new Vector3(-1.85f, 0f, -6.4f), Quaternion.Euler(0f, -20f, 0f));

            Material standMat = VRSupermarketAssetGenerator.GetOrCreateURPMaterial("Mat_KioskStand", new Color(0.14f, 0.20f, 0.30f), 0.7f, 0.35f);
            CreateBox("KioskBase", kioskObj.transform, new Vector3(0f, 0.06f, 0f), new Vector3(0.95f, 0.12f, 0.65f), standMat, true);
            CreateBox("KioskPillar", kioskObj.transform, new Vector3(0f, 0.78f, 0.08f), new Vector3(0.28f, 1.40f, 0.18f), standMat, true);

            Canvas kioskCanvas = CreateWorldCanvas("EntranceKioskCanvas", kioskObj.transform,
                new Vector3(0f, 1.62f, -0.02f), Quaternion.identity, new Vector2(820f, 580f), 0.0014f);

            // --- MÀN HÌNH 1: MAIN MENU ---
            GameObject mainPanel = CreatePanel(kioskCanvas.transform, "Screen1_MainMenuPanel",
                Vector2.zero, new Vector2(800f, 560f), new Color(0.06f, 0.12f, 0.22f, 0.97f));
            CreateTMP(mainPanel.transform, "MainTitle", "VR SUPERMARKET", 36, FontStyles.Bold,
                new Color(0.35f, 0.88f, 1f), new Vector2(0f, 224f), new Vector2(760f, 52f), TextAlignmentOptions.Center, vnFont);
            CreateTMP(mainPanel.transform, "SubTitle", "HỆ THỐNG MÔ PHỎNG SIÊU THỊ MUA SẮM THỰC TẾ ẢO", 19, FontStyles.Normal,
                new Color(0.82f, 0.90f, 0.98f), new Vector2(0f, 180f), new Vector2(760f, 34f), TextAlignmentOptions.Center, vnFont);

            Button btnOpenStart = CreateButton(mainPanel.transform, "BtnOpenStartScreen",
                "CHỌN NHIỆM VỤ & BẮT ĐẦU (START GAME)", new Vector2(0f, 108f), new Vector2(560f, 58f),
                new Color(0.12f, 0.66f, 0.36f), vnFont, 21);
            UnityEventTools.AddVoidPersistentListener(btnOpenStart.onClick, gameManager.OpenStartGameScreen);

            Button btnOpenGuide = CreateButton(mainPanel.transform, "BtnInstructions",
                "HƯỚNG DẪN TƯƠNG TÁC (INSTRUCTIONS)", new Vector2(0f, 36f), new Vector2(560f, 54f),
                new Color(0.14f, 0.48f, 0.82f), vnFont, 20);
            UnityEventTools.AddVoidPersistentListener(btnOpenGuide.onClick, gameManager.OpenInstructionsScreen);

            TMP_Text locoStatus = CreateTMP(mainPanel.transform, "LocomotionStatus",
                "Di chuyển: Continuous Move\nXoay góc nhìn: Snap Turn", 18, FontStyles.Normal,
                new Color(0.98f, 0.88f, 0.45f), new Vector2(0f, -38f), new Vector2(700f, 60f), TextAlignmentOptions.Center, vnFont);

            Button btnMoveToggle = CreateButton(mainPanel.transform, "BtnToggleMove",
                "ĐỔI MOVE / TELEPORT", new Vector2(-150f, -112f), new Vector2(270f, 50f),
                new Color(0.24f, 0.36f, 0.56f), vnFont, 18);
            UnityEventTools.AddVoidPersistentListener(btnMoveToggle.onClick, uiManager.OnClickToggleMoveMode);

            Button btnTurnToggle = CreateButton(mainPanel.transform, "BtnToggleTurn",
                "ĐỔI SNAP / SMOOTH TURN", new Vector2(150f, -112f), new Vector2(270f, 50f),
                new Color(0.24f, 0.36f, 0.56f), vnFont, 18);
            UnityEventTools.AddVoidPersistentListener(btnTurnToggle.onClick, uiManager.OnClickToggleTurnMode);

            Button btnQuit = CreateButton(mainPanel.transform, "BtnQuit",
                "THOÁT GAME", new Vector2(0f, -198f), new Vector2(320f, 50f),
                new Color(0.75f, 0.20f, 0.24f), vnFont, 19);
            UnityEventTools.AddVoidPersistentListener(btnQuit.onClick, gameManager.QuitGame);

            uiManager.mainMenuPanel = mainPanel;
            uiManager.locomotionStatusText = locoStatus;

            // --- MÀN HÌNH 2: START GAME ---
            GameObject startPanel = CreatePanel(kioskCanvas.transform, "Screen2_StartGamePanel",
                Vector2.zero, new Vector2(800f, 560f), new Color(0.07f, 0.15f, 0.25f, 0.98f));
            CreateTMP(startPanel.transform, "Header", "BẮT ĐẦU PHIÊN MUA SẮM (START GAME)", 28, FontStyles.Bold,
                new Color(0.35f, 0.96f, 0.62f), new Vector2(0f, 226f), new Vector2(760f, 46f), TextAlignmentOptions.Center, vnFont);

            TMP_Text missionPreview = CreateTMP(startPanel.transform, "MissionPreview",
                "Đơn hàng mục tiêu sẽ hiển thị tại đây...", 18, FontStyles.Normal,
                Color.white, new Vector2(0f, 68f), new Vector2(730f, 235f), TextAlignmentOptions.TopLeft, vnFont);

            Button btnEasy = CreateButton(startPanel.transform, "BtnStartEasy",
                "ĐƠN DỄ (3 MÓN)", new Vector2(-245f, -108f), new Vector2(230f, 58f),
                new Color(0.16f, 0.62f, 0.42f), vnFont, 19);
            UnityEventTools.AddIntPersistentListener(btnEasy.onClick, gameManager.StartShoppingSession, 3);

            Button btnNormal = CreateButton(startPanel.transform, "BtnStartNormal",
                "ĐƠN CHUẨN (5 MÓN)", new Vector2(0f, -108f), new Vector2(240f, 58f),
                new Color(0.12f, 0.54f, 0.88f), vnFont, 19);
            UnityEventTools.AddIntPersistentListener(btnNormal.onClick, gameManager.StartShoppingSession, 5);

            Button btnHard = CreateButton(startPanel.transform, "BtnStartHard",
                "THỬ THÁCH (7 MÓN)", new Vector2(245f, -108f), new Vector2(230f, 58f),
                new Color(0.84f, 0.42f, 0.14f), vnFont, 19);
            UnityEventTools.AddIntPersistentListener(btnHard.onClick, gameManager.StartShoppingSession, 7);

            Button btnStartBack = CreateButton(startPanel.transform, "BtnBackToMenu",
                "QUAY LẠI MAIN MENU", new Vector2(0f, -198f), new Vector2(340f, 50f),
                new Color(0.28f, 0.36f, 0.48f), vnFont, 19);
            UnityEventTools.AddVoidPersistentListener(btnStartBack.onClick, gameManager.EnterMainMenuState);

            uiManager.startGamePanel = startPanel;
            uiManager.startGameMissionPreviewText = missionPreview;
            startPanel.SetActive(false);

            // --- MÀN HÌNH 3: INSTRUCTIONS ---
            GameObject guidePanel = CreatePanel(kioskCanvas.transform, "Screen3_InstructionsPanel",
                Vector2.zero, new Vector2(800f, 560f), new Color(0.07f, 0.13f, 0.24f, 0.98f));
            CreateTMP(guidePanel.transform, "Header", "HƯỚNG DẪN ĐIỀU KHIỂN & MUA SẮM", 28, FontStyles.Bold,
                new Color(0.45f, 0.88f, 1f), new Vector2(0f, 226f), new Vector2(760f, 46f), TextAlignmentOptions.Center, vnFont);

            string guideContent =
                "<b>1. ĐIỀU KHIỂN KÍNH THỰC TẾ ẢO (VR CONTROLLERS):</b>\n" +
                "• <b>Joystick Trái:</b> Di chuyển mượt (Continuous Move) hoặc đẩy lên để Dịch chuyển (Teleport).\n" +
                "• <b>Joystick Phải:</b> Xoay góc nhìn (Snap Turn 45° / Smooth Turn).\n" +
                "• <b>Nút Grip (Cò nắm):</b> Cầm, xoay sản phẩm trên kệ, thả vào Giỏ hàng hoặc nắm kéo xe đẩy.\n" +
                "• <b>Nút Trigger (Cò trỏ):</b> Bấm các nút trên màn hình giao diện VR.\n" +
                "• <b>Nút B (Tay phải):</b> Gọi xe đẩy Giỏ hàng đến ngay trước mặt  |  <b>Nút Menu:</b> Tạm dừng.\n\n" +
                "<b>2. CHẾ ĐỘ DEMO TRÊN MÁY TÍNH (KHÔNG CẦN KÍNH VR):</b>\n" +
                "• <b>W / A / S / D:</b> Di chuyển  |  <b>Giữ Chuột Phải:</b> Xoay góc nhìn.\n" +
                "• <b>Chuột Trái hoặc Phím E:</b> Cầm / Thả sản phẩm vào giỏ & Bấm nút UI.\n" +
                "• <b>Phím C:</b> Gọi Giỏ hàng lại gần  |  <b>Phím R:</b> Xoay SP  |  <b>Phím Esc:</b> Mở Pause Menu.";

            CreateTMP(guidePanel.transform, "GuideBody", guideContent, 18, FontStyles.Normal,
                Color.white, new Vector2(0f, 18f), new Vector2(745f, 340f), TextAlignmentOptions.TopLeft, vnFont);

            Button btnGuideStart = CreateButton(guidePanel.transform, "BtnStartNow",
                "ĐÃ HIỂU - BẮT ĐẦU MUA SẮM NGAY", new Vector2(-170f, -205f), new Vector2(390f, 54f),
                new Color(0.12f, 0.66f, 0.36f), vnFont, 19);
            UnityEventTools.AddIntPersistentListener(btnGuideStart.onClick, gameManager.StartShoppingSession, 5);

            Button btnGuideBack = CreateButton(guidePanel.transform, "BtnBack",
                "QUAY LẠI", new Vector2(215f, -205f), new Vector2(260f, 54f),
                new Color(0.28f, 0.36f, 0.48f), vnFont, 19);
            UnityEventTools.AddVoidPersistentListener(btnGuideBack.onClick, gameManager.EnterMainMenuState);

            uiManager.instructionsPanel = guidePanel;
            guidePanel.SetActive(false);
        }

        private static void BuildFloatingPauseMenu(
            Transform root,
            UIManager uiManager,
            GameManager gameManager,
            ShoppingCart shoppingCart,
            TMP_FontAsset vnFont)
        {
            Canvas pauseCanvas = CreateWorldCanvas("06_Screen9_PauseMenuCanvas", root,
                new Vector3(0f, 1.6f, -5.0f), Quaternion.identity, new Vector2(680f, 540f), 0.0013f);

            GameObject pausePanel = CreatePanel(pauseCanvas.transform, "PauseMenuPanel",
                Vector2.zero, new Vector2(660f, 520f), new Color(0.05f, 0.10f, 0.19f, 0.97f));

            CreateTMP(pausePanel.transform, "Title", "TẠM DỪNG (PAUSE MENU)", 28, FontStyles.Bold,
                new Color(1f, 0.85f, 0.32f), new Vector2(0f, 212f), new Vector2(620f, 44f), TextAlignmentOptions.Center, vnFont);

            TMP_Text pauseLocoTxt = CreateTMP(pausePanel.transform, "PauseLocomotionText",
                "Chế độ di chuyển hiện tại", 18, FontStyles.Normal,
                new Color(0.75f, 0.88f, 1f), new Vector2(0f, 152f), new Vector2(600f, 54f), TextAlignmentOptions.Center, vnFont);

            Button btnResume = CreateButton(pausePanel.transform, "BtnResume",
                "TIẾP TỤC MUA SẮM", new Vector2(0f, 82f), new Vector2(460f, 52f),
                new Color(0.12f, 0.66f, 0.36f), vnFont, 20);
            UnityEventTools.AddVoidPersistentListener(btnResume.onClick, gameManager.ResumeGame);

            Button btnSummonCart = CreateButton(pausePanel.transform, "BtnSummonCart",
                "GỌI XE ĐẨY GIỎ HÀNG ĐẾN GẦN", new Vector2(0f, 18f), new Vector2(460f, 50f),
                new Color(0.14f, 0.50f, 0.84f), vnFont, 19);
            UnityEventTools.AddVoidPersistentListener(btnSummonCart.onClick, shoppingCart.SummonCartToPlayer);

            Button btnPMode = CreateButton(pausePanel.transform, "BtnPauseMoveMode",
                "ĐỔI MOVE / TELEPORT", new Vector2(-120f, -46f), new Vector2(220f, 48f),
                new Color(0.24f, 0.36f, 0.56f), vnFont, 17);
            UnityEventTools.AddVoidPersistentListener(btnPMode.onClick, uiManager.OnClickToggleMoveMode);

            Button btnPTurn = CreateButton(pausePanel.transform, "BtnPauseTurnMode",
                "ĐỔI SNAP / SMOOTH", new Vector2(120f, -46f), new Vector2(220f, 48f),
                new Color(0.24f, 0.36f, 0.56f), vnFont, 17);
            UnityEventTools.AddVoidPersistentListener(btnPTurn.onClick, uiManager.OnClickToggleTurnMode);

            Button btnRestart = CreateButton(pausePanel.transform, "BtnPauseRestart",
                "CHƠI LẠI LƯỢT MỚI", new Vector2(-120f, -118f), new Vector2(220f, 50f),
                new Color(0.82f, 0.45f, 0.14f), vnFont, 18);
            UnityEventTools.AddVoidPersistentListener(btnRestart.onClick, gameManager.RestartGame);

            Button btnMainMenu = CreateButton(pausePanel.transform, "BtnPauseMainMenu",
                "VỀ MAIN MENU", new Vector2(120f, -118f), new Vector2(220f, 50f),
                new Color(0.32f, 0.40f, 0.52f), vnFont, 18);
            UnityEventTools.AddVoidPersistentListener(btnMainMenu.onClick, gameManager.EnterMainMenuState);

            Button btnQuit = CreateButton(pausePanel.transform, "BtnPauseQuit",
                "THOÁT GAME", new Vector2(0f, -192f), new Vector2(300f, 48f),
                new Color(0.75f, 0.20f, 0.24f), vnFont, 18);
            UnityEventTools.AddVoidPersistentListener(btnQuit.onClick, gameManager.QuitGame);

            uiManager.pauseMenuCanvasRoot = pauseCanvas.gameObject;
            uiManager.pauseLocomotionLabel = pauseLocoTxt;
            pauseCanvas.gameObject.SetActive(false);

            EditorUtility.SetDirty(uiManager);
        }

        // =====================================================================
        // HÀM TIỆN ÍCH DỰNG UI WORLD SPACE, MESH & HIỆU ỨNG
        // =====================================================================
        private static ParticleSystem CreateCelebrationParticles(Transform parent)
        {
            GameObject vfxObj = new GameObject("MissionCompleteConfettiVFX");
            vfxObj.transform.SetParent(parent, false);
            vfxObj.transform.position = new Vector3(0f, 2.2f, 6.0f);

            ParticleSystem ps = vfxObj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 2.0f;
            main.startLifetime = 2.4f;
            main.startSpeed = 4.2f;
            main.startSize = 0.08f;
            main.gravityModifier = 0.85f;
            main.maxParticles = 150;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.25f, 0.95f, 0.55f),
                new Color(1.0f, 0.82f, 0.20f));

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 90) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 38f;
            shape.radius = 0.25f;

            ParticleSystemRenderer psr = vfxObj.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.sharedMaterial = VRSupermarketAssetGenerator.GetOrCreateURPMaterial(
                    "Mat_ConfettiParticle", new Color(1f, 0.9f, 0.3f), 0.5f, 0f);
            }

            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return ps;
        }

        private static Canvas CreateWorldCanvas(
            string name,
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            Vector2 pixelSize,
            float worldScale)
        {
            GameObject canvasObj = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObj.transform.SetParent(parent, false);
            canvasObj.transform.localPosition = localPos;
            canvasObj.transform.localRotation = localRot;
            canvasObj.transform.localScale = Vector3.one * worldScale;

            RectTransform rt = canvasObj.GetComponent<RectTransform>();
            rt.sizeDelta = pixelSize;

            Canvas c = canvasObj.GetComponent<Canvas>();
            c.renderMode = RenderMode.WorldSpace;

            CanvasScaler cs = canvasObj.GetComponent<CanvasScaler>();
            cs.dynamicPixelsPerUnit = 10f;

            // Tích hợp TrackedDeviceGraphicRaycaster để tia Laser tay cầm VR click mượt mà vào mọi nút UI
            canvasObj.AddComponent<TrackedDeviceGraphicRaycaster>();
            return c;
        }

        private static GameObject CreatePanel(Transform parent, string name, Vector2 anchoredPos, Vector2 size, Color bgColor)
        {
            GameObject panel = new GameObject(name, typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(parent, false);
            RectTransform rt = panel.GetComponent<RectTransform>();
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image img = panel.GetComponent<Image>();
            img.color = bgColor;
            return panel;
        }

        private static TMP_Text CreateTMP(
            Transform parent,
            string name,
            string content,
            float fontSize,
            FontStyles style,
            Color color,
            Vector2 anchoredPos,
            Vector2 size,
            TextAlignmentOptions alignment,
            TMP_FontAsset font)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.enableWordWrapping = true;
            return tmp;
        }

        private static Button CreateButton(
            Transform parent,
            string name,
            string label,
            Vector2 anchoredPos,
            Vector2 size,
            Color btnColor,
            TMP_FontAsset font,
            float fontSize)
        {
            GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);

            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image img = btnObj.GetComponent<Image>();
            img.color = btnColor;

            Button btn = btnObj.GetComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            cb.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
            btn.colors = cb;

            CreateTMP(btnObj.transform, "Label", label, fontSize, FontStyles.Bold,
                Color.white, Vector2.zero, size - new Vector2(16f, 8f), TextAlignmentOptions.Center, font);

            return btn;
        }

        private static void Create3DSignText(
            Transform parent,
            string name,
            string text,
            Vector3 localPos,
            Quaternion localRot,
            float fontSize,
            Color color,
            Vector2 rectSize,
            TMP_FontAsset font)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;

            TextMeshPro tmp = go.AddComponent<TextMeshPro>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize * 10f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = rectSize;
        }

        private static GameObject CreateBox(
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 localScale,
            Material mat,
            bool keepCollider)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = localPos;
            box.transform.localScale = localScale;

            if (!keepCollider)
            {
                Collider c = box.GetComponent<Collider>();
                if (c != null) UnityEngine.Object.DestroyImmediate(c);
            }

            Renderer r = box.GetComponent<Renderer>();
            if (r != null && mat != null)
            {
                r.sharedMaterial = mat;
            }

            return box;
        }

        private static void RegisterSceneInBuildSettings(string targetScenePath)
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(targetScenePath, true)
            };

            EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes;
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i].path != targetScenePath)
                {
                    scenes.Add(existing[i]);
                }
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void WriteVerificationReport(int catalogCount, int shelfInstanceCount)
        {
            Directory.CreateDirectory("Logs");
            string json =
                "{\n" +
                "  \"status\": \"success\",\n" +
                $"  \"scenePath\": \"{ScenePath}\",\n" +
                $"  \"productTypesCreated\": {catalogCount},\n" +
                $"  \"shelfProductInstances\": {shelfInstanceCount},\n" +
                $"  \"timestamp\": \"{DateTime.Now:O}\"\n" +
                "}";
            File.WriteAllText(BuildReportPath, json);
        }
    }
}
#endif
