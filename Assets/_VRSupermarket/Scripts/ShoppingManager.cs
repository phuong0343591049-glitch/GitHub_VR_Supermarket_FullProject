using System.Collections.Generic;
using UnityEngine;

namespace VRSupermarket
{
    /// <summary>
    /// Quản lý danh mục hàng hóa (15+ sản phẩm) và toàn bộ sản phẩm thực tế đặt trên các dãy kệ siêu thị.
    /// Hỗ trợ tra cứu thông tin mặt hàng, kiểm kê và đưa toàn bộ kệ hàng về trạng thái đầy ắp ban đầu khi chơi mới.
    /// </summary>
    public class ShoppingManager : MonoBehaviour
    {
        public static ShoppingManager Instance { get; private set; }

        [Header("Danh mục toàn bộ mặt hàng trong siêu thị (15+ loại)")]
        public List<ProductData> productCatalog = new List<ProductData>();

        [Header("Danh sách thực thể hàng hóa trên kệ")]
        [SerializeField] private List<ProductInteraction> sceneProducts = new List<ProductInteraction>();

        private readonly Dictionary<string, ProductData> catalogById = new Dictionary<string, ProductData>();

        public IReadOnlyList<ProductData> AllProducts => productCatalog;
        public IReadOnlyList<ProductInteraction> SceneProducts => sceneProducts;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            RebuildCatalogLookup();
        }

        private void Start()
        {
            RefreshSceneProductList();
            if (sceneProducts.Count == 0 && productCatalog.Count > 0)
            {
                SpawnRuntimeFallbackStock();
            }
        }

        /// <summary>
        /// Dự phòng an toàn: Nếu Scene chưa kịp lưu hàng hóa trên kệ ở Edit Mode, tự động lấp đầy kệ ngay khi nhấn Play.
        /// </summary>
        private void SpawnRuntimeFallbackStock()
        {
            string[] shelfNames =
            {
                "Shelf_Zone2_ThucPham_A",
                "Shelf_Zone2_TraiCayTuoi",
                "Shelf_Zone3_DoUong",
                "Shelf_Zone4_BanhKeo",
                "Shelf_Zone5_DoGiaDung"
            };

            float[] tierHeights = { 0.48f, 0.95f, 1.41f };
            int catalogIdx = 0;

            for (int s = 0; s < shelfNames.Length; s++)
            {
                GameObject shelfObj = GameObject.Find(shelfNames[s]);
                if (shelfObj == null) continue;

                for (int t = 0; t < tierHeights.Length; t++)
                {
                    ProductData pd = productCatalog[catalogIdx % productCatalog.Count];
                    catalogIdx++;
                    if (pd == null || pd.productPrefab == null) continue;

                    for (int row = 0; row < 2; row++)
                    {
                        float zLocal = row == 0 ? -0.12f : 0.05f;
                        for (int i = 0; i < 6; i++)
                        {
                            GameObject item = Instantiate(pd.productPrefab, shelfObj.transform);
                            item.transform.localPosition = new Vector3(-0.75f + i * 0.30f, tierHeights[t], zLocal);
                            item.transform.localRotation = Quaternion.identity;

                            ProductInteraction pi = item.GetComponent<ProductInteraction>();
                            if (pi != null)
                            {
                                pi.productData = pd;
                                pi.OverrideShelfSpawnPoint(item.transform.position, item.transform.rotation, shelfObj.transform);
                                RegisterSceneProduct(pi);
                            }
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Tạo bảng băm tra cứu nhanh ProductData theo mã sản phẩm (SP001..SP016).
        /// </summary>
        public void RebuildCatalogLookup()
        {
            catalogById.Clear();
            for (int i = 0; i < productCatalog.Count; i++)
            {
                ProductData data = productCatalog[i];
                if (data != null && !string.IsNullOrEmpty(data.productId))
                {
                    catalogById[data.productId] = data;
                }
            }
        }

        /// <summary>
        /// Đăng ký một vật thể sản phẩm trên kệ vào danh sách quản lý.
        /// </summary>
        public void RegisterSceneProduct(ProductInteraction product)
        {
            if (product != null && !sceneProducts.Contains(product))
            {
                sceneProducts.Add(product);
            }
        }

        /// <summary>
        /// Quét toàn bộ sản phẩm đang có mặt trong Scene để đồng bộ danh sách.
        /// </summary>
        public void RefreshSceneProductList()
        {
            ProductInteraction[] found = FindObjectsOfType<ProductInteraction>(true);
            for (int i = 0; i < found.Length; i++)
            {
                RegisterSceneProduct(found[i]);
            }
            RebuildCatalogLookup();
        }

        /// <summary>
        /// Tìm thông tin sản phẩm gốc theo mã mặt hàng.
        /// </summary>
        public ProductData GetProductDataById(string productId)
        {
            if (string.IsNullOrEmpty(productId))
            {
                return null;
            }

            if (catalogById.Count == 0 && productCatalog.Count > 0)
            {
                RebuildCatalogLookup();
            }

            catalogById.TryGetValue(productId, out ProductData result);
            return result;
        }

        /// <summary>
        /// Lọc danh sách các mặt hàng thuộc một khu vực cụ thể (Thực phẩm, Đồ uống, Bánh kẹo, Đồ gia dụng).
        /// </summary>
        public List<ProductData> GetProductsByCategory(ProductCategory category)
        {
            List<ProductData> filtered = new List<ProductData>();
            for (int i = 0; i < productCatalog.Count; i++)
            {
                if (productCatalog[i] != null && productCatalog[i].category == category)
                {
                    filtered.Add(productCatalog[i]);
                }
            }
            return filtered;
        }

        /// <summary>
        /// Sắp xếp lại toàn bộ sản phẩm về đúng vị trí kệ trưng bày ban đầu khi bắt đầu lượt mua sắm mới.
        /// </summary>
        public void RestockAllShelves()
        {
            RefreshSceneProductList();
            for (int i = 0; i < sceneProducts.Count; i++)
            {
                if (sceneProducts[i] != null)
                {
                    sceneProducts[i].ReturnToShelf();
                }
            }
        }

        /// <summary>
        /// Đếm số lượng hộp vật lý của một mã sản phẩm đang có sẵn trên kệ để MissionManager không tạo nhiệm vụ vượt tồn kho.
        /// </summary>
        public int CountAvailableStockInScene(string productId)
        {
            if (string.IsNullOrEmpty(productId))
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < sceneProducts.Count; i++)
            {
                ProductInteraction p = sceneProducts[i];
                if (p != null && p.productData != null && p.productData.productId == productId)
                {
                    count++;
                }
            }
            return count;
        }
    }
}
