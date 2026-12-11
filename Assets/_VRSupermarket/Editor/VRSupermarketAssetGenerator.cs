#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VRSupermarket.EditorTools
{
    /// <summary>
    /// Trình sinh tự động tài nguyên chuẩn cho dự án VR Supermarket:
    /// - Font chữ tiếng Việt Dynamic SDF cho TextMeshPro (không lỗi dấu tiếng Việt).
    /// - Vật liệu URP Lit màu sắc hài hòa.
    /// - 16 ScriptableObject ProductData + 16 Prefab mô hình 3D sản phẩm có đầy đủ
    ///   Collider + Rigidbody + XRGrabInteractable + ProductInteraction + Nhãn giá nổi.
    /// </summary>
    public static class VRSupermarketAssetGenerator
    {
        public const string RootFolder = "Assets/_VRSupermarket";
        public const string MaterialsFolder = RootFolder + "/Materials";
        public const string DataProductsFolder = RootFolder + "/Data/Products";
        public const string PrefabsProductsFolder = RootFolder + "/Prefabs/Products";
        public const string FontsFolder = RootFolder + "/Fonts";
        public const string AudioFolder = RootFolder + "/Audio";

        private struct ProductSpec
        {
            public string id;
            public string name;
            public ProductCategory category;
            public float price;
            public string unit;
            public ProductVisualShape shape;
            public Color primary;
            public Color accent;
            public Vector3 size;
            public float mass;

            public ProductSpec(
                string id,
                string name,
                ProductCategory category,
                float price,
                string unit,
                ProductVisualShape shape,
                Color primary,
                Color accent,
                Vector3 size,
                float mass)
            {
                this.id = id;
                this.name = name;
                this.category = category;
                this.price = price;
                this.unit = unit;
                this.shape = shape;
                this.primary = primary;
                this.accent = accent;
                this.size = size;
                this.mass = mass;
            }
        }

        /// <summary>
        /// Tạo hoặc tải Font TextMeshPro hỗ trợ đầy đủ dấu tiếng Việt từ SegoeUI.ttf.
        /// </summary>
        public static TMP_FontAsset GetOrCreateVietnameseFont()
        {
            string sdfPath = FontsFolder + "/SegoeUI_Vietnamese_SDF.asset";
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(sdfPath);
            if (existing != null && existing.material != null && existing.atlasTexture != null)
            {
                return existing;
            }

            if (existing != null)
            {
                AssetDatabase.DeleteAsset(sdfPath);
            }

            Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(FontsFolder + "/SegoeUI.ttf");
            if (sourceFont == null)
            {
                sourceFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Fonts/LiberationSans.ttf");
            }

            if (sourceFont == null)
            {
                return TMP_Settings.defaultFontAsset;
            }

            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
                sourceFont,
                90,
                9,
                GlyphRenderMode.SDFAA,
                1024,
                1024,
                AtlasPopulationMode.Dynamic,
                true);

            fontAsset.name = "SegoeUI_Vietnamese_SDF";
            AssetDatabase.CreateAsset(fontAsset, sdfPath);

            if (fontAsset.atlasTextures != null && fontAsset.atlasTextures.Length > 0 && fontAsset.atlasTextures[0] != null)
            {
                fontAsset.atlasTextures[0].name = "SegoeUI_Vietnamese_Atlas";
                AssetDatabase.AddObjectToAsset(fontAsset.atlasTextures[0], fontAsset);
            }

            if (fontAsset.material != null)
            {
                fontAsset.material.name = "SegoeUI_Vietnamese_Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }

            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            return fontAsset;
        }

        /// <summary>
        /// Tạo hoặc tải Material chuẩn Universal Render Pipeline (URP/Lit) để không bao giờ bị lỗi màu hồng.
        /// </summary>
        public static Material GetOrCreateURPMaterial(string matName, Color color, float smoothness = 0.45f, float metallic = 0.05f, bool emission = false, Color emissionColor = default)
        {
            string safeName = matName.Replace(" ", "_").Replace("/", "_");
            string path = $"{MaterialsFolder}/{safeName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader && shader != null)
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);

            if (emission)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.SetColor("_EmissionColor", emissionColor);
                }
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// Tạo vật liệu kính trong suốt cho cửa ra vào siêu thị và thành rổ xe đẩy.
        /// </summary>
        public static Material GetOrCreateGlassMaterial(string matName, Color tintColor)
        {
            string path = $"{MaterialsFolder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");

            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }

            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tintColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tintColor);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.9f);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// Khởi tạo đầy đủ 16 mặt hàng (vượt yêu cầu tối thiểu 15 sản phẩm) cùng Prefab 3D chi tiết.
        /// </summary>
        public static List<ProductData> GenerateAll16Products(TMP_FontAsset vnFont)
        {
            ProductSpec[] specs = new ProductSpec[]
            {
                // Khu Thực phẩm
                new ProductSpec("SP001", "Sữa Tươi Tiệt Trùng 1L", ProductCategory.ThucPham, 32000f, "Hộp", ProductVisualShape.CartonBox,
                    new Color(0.92f, 0.96f, 1.0f), new Color(0.12f, 0.48f, 0.92f), new Vector3(0.09f, 0.21f, 0.07f), 1.0f),
                new ProductSpec("SP005", "Mì Ăn Liền Tôm Chua Cay", ProductCategory.ThucPham, 5000f, "Gói", ProductVisualShape.Bag,
                    new Color(0.95f, 0.22f, 0.28f), new Color(1.0f, 0.82f, 0.18f), new Vector3(0.13f, 0.10f, 0.05f), 0.12f),
                new ProductSpec("SP007", "Gạo Thơm ST25 Túi 2Kg", ProductCategory.ThucPham, 55000f, "Túi", ProductVisualShape.Bag,
                    new Color(0.96f, 0.92f, 0.78f), new Color(0.18f, 0.65f, 0.32f), new Vector3(0.16f, 0.23f, 0.09f), 2.0f),
                new ProductSpec("SP008", "Dầu Ăn Thượng Hạng 1L", ProductCategory.ThucPham, 42000f, "Chai", ProductVisualShape.Bottle,
                    new Color(0.98f, 0.78f, 0.15f), new Color(0.85f, 0.18f, 0.15f), new Vector3(0.09f, 0.24f, 0.09f), 0.95f),
                new ProductSpec("SP009", "Trứng Gà Sạch Vỉ 10 Quả", ProductCategory.ThucPham, 35000f, "Vỉ", ProductVisualShape.Tray,
                    new Color(0.88f, 0.72f, 0.52f), new Color(0.96f, 0.88f, 0.76f), new Vector3(0.20f, 0.08f, 0.11f), 0.6f),
                new ProductSpec("SP010", "Bánh Mì Sandwich Tươi", ProductCategory.ThucPham, 22000f, "Gói", ProductVisualShape.Tray,
                    new Color(0.86f, 0.58f, 0.26f), new Color(0.98f, 0.92f, 0.75f), new Vector3(0.14f, 0.12f, 0.18f), 0.35f),
                new ProductSpec("SP011", "Táo Đỏ Mỹ Nhập Khẩu", ProductCategory.ThucPham, 15000f, "Trái", ProductVisualShape.Fruit,
                    new Color(0.88f, 0.14f, 0.18f), new Color(0.22f, 0.68f, 0.22f), new Vector3(0.09f, 0.09f, 0.09f), 0.22f),
                new ProductSpec("SP012", "Cam Sành Tươi Mọng", ProductCategory.ThucPham, 12000f, "Trái", ProductVisualShape.Fruit,
                    new Color(0.98f, 0.52f, 0.08f), new Color(0.18f, 0.62f, 0.20f), new Vector3(0.09f, 0.09f, 0.09f), 0.22f),

                // Khu Đồ uống
                new ProductSpec("SP002", "Nước Suối Tinh Khiết", ProductCategory.DoUong, 6000f, "Chai", ProductVisualShape.Bottle,
                    new Color(0.62f, 0.88f, 0.99f), new Color(0.08f, 0.45f, 0.88f), new Vector3(0.075f, 0.22f, 0.075f), 0.5f),
                new ProductSpec("SP003", "Nước Ngọt Cola Lon", ProductCategory.DoUong, 12000f, "Lon", ProductVisualShape.Can,
                    new Color(0.88f, 0.10f, 0.16f), new Color(0.96f, 0.96f, 0.96f), new Vector3(0.07f, 0.13f, 0.07f), 0.35f),
                new ProductSpec("SP016", "Nước Cam Ép Nguyên Chất", ProductCategory.DoUong, 38000f, "Hộp", ProductVisualShape.CartonBox,
                    new Color(1.0f, 0.62f, 0.12f), new Color(0.16f, 0.68f, 0.28f), new Vector3(0.09f, 0.21f, 0.07f), 1.0f),

                // Khu Bánh kẹo
                new ProductSpec("SP004", "Bánh Quy Bơ Đan Mạch", ProductCategory.BanhKeo, 45000f, "Hộp", ProductVisualShape.CartonBox,
                    new Color(0.14f, 0.32f, 0.72f), new Color(0.96f, 0.80f, 0.28f), new Vector3(0.16f, 0.09f, 0.16f), 0.45f),
                new ProductSpec("SP006", "Kẹo Trái Cây Tổng Hợp", ProductCategory.BanhKeo, 18000f, "Gói", ProductVisualShape.Bag,
                    new Color(0.94f, 0.28f, 0.64f), new Color(0.32f, 0.88f, 0.95f), new Vector3(0.12f, 0.16f, 0.06f), 0.2f),

                // Khu Đồ gia dụng
                new ProductSpec("SP013", "Xà Phòng Kháng Khuẩn", ProductCategory.DoGiaDung, 16000f, "Bánh", ProductVisualShape.CartonBox,
                    new Color(0.24f, 0.82f, 0.74f), new Color(0.96f, 0.98f, 1.0f), new Vector3(0.11f, 0.06f, 0.075f), 0.18f),
                new ProductSpec("SP014", "Dầu Gội Thảo Dược", ProductCategory.DoGiaDung, 78000f, "Chai", ProductVisualShape.Bottle,
                    new Color(0.46f, 0.24f, 0.76f), new Color(0.92f, 0.78f, 0.98f), new Vector3(0.09f, 0.23f, 0.07f), 0.68f),
                new ProductSpec("SP015", "Kem Đánh Răng Trắng Sáng", ProductCategory.DoGiaDung, 28000f, "Hộp", ProductVisualShape.CartonBox,
                    new Color(0.12f, 0.64f, 0.94f), new Color(0.95f, 0.24f, 0.30f), new Vector3(0.18f, 0.055f, 0.055f), 0.22f)
            };

            List<ProductData> createdList = new List<ProductData>();

            for (int i = 0; i < specs.Length; i++)
            {
                ProductSpec sp = specs[i];
                string assetPath = $"{DataProductsFolder}/{sp.id}.asset";
                ProductData data = AssetDatabase.LoadAssetAtPath<ProductData>(assetPath);
                if (data == null)
                {
                    data = ScriptableObject.CreateInstance<ProductData>();
                    AssetDatabase.CreateAsset(data, assetPath);
                }

                data.productId = sp.id;
                data.productName = sp.name;
                data.category = sp.category;
                data.unitPrice = sp.price;
                data.unitName = sp.unit;
                data.visualShape = sp.shape;
                data.primaryColor = sp.primary;
                data.accentColor = sp.accent;
                data.worldDimensions = sp.size;
                data.massKg = sp.mass;
                data.description = $"{sp.name} - Mặt hàng khu vực {data.GetCategoryDisplayName()}.";

                GameObject prefab = BuildOrUpdateProductPrefab(data, vnFont);

                // Reload lại từ AssetDatabase sau khi PrefabUtility.SaveAsPrefabAsset kích hoạt Reimport
                ProductData reloadedData = AssetDatabase.LoadAssetAtPath<ProductData>(assetPath);
                GameObject reloadedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsProductsFolder}/Product_{sp.id}.prefab");
                if (reloadedData != null)
                {
                    reloadedData.productPrefab = reloadedPrefab != null ? reloadedPrefab : prefab;
                    EditorUtility.SetDirty(reloadedData);
                    createdList.Add(reloadedData);
                }
            }

            AssetDatabase.SaveAssets();

            // Đảm bảo danh sách trả về là các Object sống sau SaveAssets
            List<ProductData> finalValidList = new List<ProductData>();
            for (int i = 0; i < specs.Length; i++)
            {
                ProductData validData = AssetDatabase.LoadAssetAtPath<ProductData>($"{DataProductsFolder}/{specs[i].id}.asset");
                if (validData != null)
                {
                    finalValidList.Add(validData);
                }
            }

            return finalValidList;
        }

        /// <summary>
        /// Dựng mô hình 3D đa khối bắt mắt cho từng loại sản phẩm (Chai có cổ & nắp, Lon có viền kim loại,
        /// Trái cây có cuống lá, Hộp có dải nhãn hiệu & tem giá...) kèm Collider, Rigidbody, XRGrabInteractable.
        /// </summary>
        private static GameObject BuildOrUpdateProductPrefab(ProductData data, TMP_FontAsset vnFont)
        {
            string prefabPath = $"{PrefabsProductsFolder}/Product_{data.productId}.prefab";
            GameObject root = new GameObject($"Product_{data.productId}_{data.productName}");

            Material primaryMat = GetOrCreateURPMaterial($"Mat_{data.productId}_Primary", data.primaryColor, 0.55f, 0.05f);
            Material accentMat = GetOrCreateURPMaterial($"Mat_{data.productId}_Accent", data.accentColor, 0.65f, 0.10f);
            Material labelBackMat = GetOrCreateURPMaterial("Mat_ProductTooltipBg", new Color(0.08f, 0.12f, 0.20f), 0.2f, 0f);

            Vector3 dim = data.worldDimensions;
            GameObject visualContainer = new GameObject("VisualModel");
            visualContainer.transform.SetParent(root.transform, false);

            switch (data.visualShape)
            {
                case ProductVisualShape.Bottle:
                    {
                        // Thân chai
                        GameObject body = CreateMeshPart(PrimitiveType.Cylinder, "BottleBody", visualContainer.transform,
                            new Vector3(0f, dim.y * 0.38f, 0f), new Vector3(dim.x, dim.y * 0.38f, dim.z), primaryMat);
                        // Nhãn đai giữa thân chai
                        CreateMeshPart(PrimitiveType.Cylinder, "BottleLabel", visualContainer.transform,
                            new Vector3(0f, dim.y * 0.38f, 0f), new Vector3(dim.x * 1.03f, dim.y * 0.14f, dim.z * 1.03f), accentMat);
                        // Cổ chai
                        CreateMeshPart(PrimitiveType.Cylinder, "BottleNeck", visualContainer.transform,
                            new Vector3(0f, dim.y * 0.82f, 0f), new Vector3(dim.x * 0.42f, dim.y * 0.10f, dim.z * 0.42f), primaryMat);
                        // Nắp chai
                        CreateMeshPart(PrimitiveType.Cylinder, "BottleCap", visualContainer.transform,
                            new Vector3(0f, dim.y * 0.94f, 0f), new Vector3(dim.x * 0.46f, dim.y * 0.05f, dim.z * 0.46f), accentMat);

                        BoxCollider bc = root.AddComponent<BoxCollider>();
                        bc.center = new Vector3(0f, dim.y * 0.5f, 0f);
                        bc.size = dim;
                        break;
                    }

                case ProductVisualShape.Can:
                    {
                        Material silverMat = GetOrCreateURPMaterial("Mat_AluminumRim", new Color(0.84f, 0.86f, 0.89f), 0.85f, 0.75f);
                        CreateMeshPart(PrimitiveType.Cylinder, "CanBody", visualContainer.transform,
                            new Vector3(0f, dim.y * 0.5f, 0f), new Vector3(dim.x, dim.y * 0.48f, dim.z), primaryMat);
                        CreateMeshPart(PrimitiveType.Cylinder, "CanBand", visualContainer.transform,
                            new Vector3(0f, dim.y * 0.52f, 0f), new Vector3(dim.x * 1.02f, dim.y * 0.12f, dim.z * 1.02f), accentMat);
                        CreateMeshPart(PrimitiveType.Cylinder, "CanTopRim", visualContainer.transform,
                            new Vector3(0f, dim.y * 0.97f, 0f), new Vector3(dim.x * 0.96f, dim.y * 0.03f, dim.z * 0.96f), silverMat);

                        BoxCollider bc = root.AddComponent<BoxCollider>();
                        bc.center = new Vector3(0f, dim.y * 0.5f, 0f);
                        bc.size = dim;
                        break;
                    }

                case ProductVisualShape.Fruit:
                    {
                        CreateMeshPart(PrimitiveType.Sphere, "FruitSphere", visualContainer.transform,
                            new Vector3(0f, dim.y * 0.5f, 0f), dim, primaryMat);
                        CreateMeshPart(PrimitiveType.Cube, "Leaf", visualContainer.transform,
                            new Vector3(0.01f, dim.y * 0.98f, 0f), new Vector3(0.028f, 0.008f, 0.014f), accentMat)
                            .transform.localRotation = Quaternion.Euler(0f, 0f, 18f);

                        SphereCollider sc = root.AddComponent<SphereCollider>();
                        sc.center = new Vector3(0f, dim.y * 0.5f, 0f);
                        sc.radius = Mathf.Max(dim.x, dim.y) * 0.52f;
                        break;
                    }

                case ProductVisualShape.Bag:
                    {
                        CreateMeshPart(PrimitiveType.Cube, "BagBody", visualContainer.transform,
                            new Vector3(0f, dim.y * 0.5f, 0f), new Vector3(dim.x, dim.y * 0.88f, dim.z), primaryMat);
                        CreateMeshPart(PrimitiveType.Cube, "BagTopSeal", visualContainer.transform,
                            new Vector3(0f, dim.y * 0.95f, 0f), new Vector3(dim.x * 1.04f, dim.y * 0.08f, dim.z * 0.35f), accentMat);
                        CreateMeshPart(PrimitiveType.Cube, "BagBanner", visualContainer.transform,
                            new Vector3(0f, dim.y * 0.52f, 0f), new Vector3(dim.x * 1.01f, dim.y * 0.28f, dim.z * 1.02f), accentMat);

                        BoxCollider bc = root.AddComponent<BoxCollider>();
                        bc.center = new Vector3(0f, dim.y * 0.5f, 0f);
                        bc.size = dim;
                        break;
                    }

                case ProductVisualShape.Tray:
                    {
                        CreateMeshPart(PrimitiveType.Cube, "TrayBase", visualContainer.transform,
                            new Vector3(0f, dim.y * 0.32f, 0f), new Vector3(dim.x, dim.y * 0.62f, dim.z), primaryMat);
                        CreateMeshPart(PrimitiveType.Cube, "TrayTopCover", visualContainer.transform,
                            new Vector3(0f, dim.y * 0.76f, 0f), new Vector3(dim.x * 0.94f, dim.y * 0.38f, dim.z * 0.94f), accentMat);

                        BoxCollider bc = root.AddComponent<BoxCollider>();
                        bc.center = new Vector3(0f, dim.y * 0.5f, 0f);
                        bc.size = dim;
                        break;
                    }

                default: // CartonBox
                    {
                        CreateMeshPart(PrimitiveType.Cube, "BoxMain", visualContainer.transform,
                            new Vector3(0f, dim.y * 0.5f, 0f), dim, primaryMat);
                        CreateMeshPart(PrimitiveType.Cube, "BoxStripe", visualContainer.transform,
                            new Vector3(0f, dim.y * 0.62f, 0f), new Vector3(dim.x * 1.01f, dim.y * 0.26f, dim.z * 1.01f), accentMat);

                        BoxCollider bc = root.AddComponent<BoxCollider>();
                        bc.center = new Vector3(0f, dim.y * 0.5f, 0f);
                        bc.size = dim;
                        break;
                    }
            }

            // Nhãn tên rút gọn trực tiếp trên mặt trước bao bì sản phẩm
            if (dim.y >= 0.08f)
            {
                GameObject frontLabelObj = new GameObject("FrontPackText");
                frontLabelObj.transform.SetParent(visualContainer.transform, false);
                frontLabelObj.transform.localPosition = new Vector3(0f, dim.y * 0.52f, -dim.z * 0.52f - 0.002f);

                TextMeshPro frontTmp = frontLabelObj.AddComponent<TextMeshPro>();
                if (vnFont != null) frontTmp.font = vnFont;
                frontTmp.text = data.productName;
                frontTmp.fontSize = 0.22f;
                frontTmp.color = Color.white;
                frontTmp.alignment = TextAlignmentOptions.Center;
                frontTmp.enableWordWrapping = true;
                frontTmp.rectTransform.sizeDelta = new Vector2(Mathf.Max(0.07f, dim.x * 0.9f), Mathf.Max(0.05f, dim.y * 0.5f));
            }

            // Bảng giá nổi (Hover Tooltip) khi người chơi hướng tay VR hoặc chuột vào sản phẩm
            GameObject tooltipRoot = new GameObject("HoverPriceTooltip");
            tooltipRoot.transform.SetParent(root.transform, false);
            tooltipRoot.transform.localPosition = new Vector3(0f, dim.y + 0.10f, 0f);

            GameObject bgQuad = CreateMeshPart(PrimitiveType.Cube, "TooltipBg", tooltipRoot.transform,
                Vector3.zero, new Vector3(0.24f, 0.075f, 0.006f), labelBackMat);
            bgQuad.name = "TooltipBg";

            GameObject tipTextObj = new GameObject("TooltipTMP");
            tipTextObj.transform.SetParent(tooltipRoot.transform, false);
            tipTextObj.transform.localPosition = new Vector3(0f, 0f, -0.005f);

            TextMeshPro tipTmp = tipTextObj.AddComponent<TextMeshPro>();
            if (vnFont != null) tipTmp.font = vnFont;
            tipTmp.fontSize = 0.23f;
            tipTmp.alignment = TextAlignmentOptions.Center;
            tipTmp.color = Color.white;
            tipTmp.rectTransform.sizeDelta = new Vector2(0.23f, 0.07f);
            tipTmp.text = $"{data.productName}\n<color=#FFE066>{data.GetFormattedPrice()}</color>";

            tooltipRoot.SetActive(false);

            // Thành phần vật lý & Tương tác VR bắt buộc theo yêu cầu đồ án
            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = Mathf.Max(0.08f, data.massKg);
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            XRGrabInteractable grab = root.AddComponent<XRGrabInteractable>();
            grab.useDynamicAttach = true;
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grab.throwOnDetach = true;

            ProductInteraction interaction = root.AddComponent<ProductInteraction>();
            interaction.productData = data;
            interaction.BindHoverUI(tooltipRoot, tipTmp);

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            return savedPrefab;
        }

        private static GameObject CreateMeshPart(
            PrimitiveType type,
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 localScale,
            Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;

            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                Object.DestroyImmediate(col);
            }

            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null)
            {
                r.sharedMaterial = mat;
            }

            return go;
        }
    }
}
#endif
