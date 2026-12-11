using System;
using UnityEngine;

namespace VRSupermarket
{
    /// <summary>
    /// Phân loại khu vực trưng bày sản phẩm trong siêu thị.
    /// </summary>
    public enum ProductCategory
    {
        ThucPham = 0,   // Khu vực thực phẩm
        DoUong = 1,     // Khu vực đồ uống
        BanhKeo = 2,    // Khu vực bánh kẹo
        DoGiaDung = 3   // Khu vực đồ gia dụng
    }

    /// <summary>
    /// Hình dáng mô hình 3D cơ bản của sản phẩm để hiển thị trực quan trên kệ.
    /// </summary>
    public enum ProductVisualShape
    {
        CartonBox,      // Hộp giấy (Sữa, Bánh quy, Kem đánh răng...)
        Bottle,         // Chai nước / Dầu ăn / Dầu gội
        Can,            // Lon nước ngọt
        Bag,            // Túi gạo / Gói mì / Túi kẹo
        Tray,           // Vỉ trứng / Ổ bánh mì
        Fruit           // Trái cây tròn (Táo, Cam)
    }

    /// <summary>
    /// ScriptableObject lưu trữ thông tin gốc của từng mặt hàng trong siêu thị VR.
    /// Có thể tạo mới trực tiếp từ menu chuột phải: Create -> VR Supermarket -> Product Data.
    /// </summary>
    [CreateAssetMenu(fileName = "NewProductData", menuName = "VR Supermarket/Product Data", order = 1)]
    public class ProductData : ScriptableObject
    {
        [Header("Thông tin định danh")]
        [Tooltip("Mã sản phẩm duy nhất (ví dụ: SP001)")]
        public string productId = "SP001";

        [Tooltip("Tên hiển thị tiếng Việt của sản phẩm")]
        public string productName = "Sản phẩm mẫu";

        [Tooltip("Nhóm ngành hàng để phân khu trưng bày")]
        public ProductCategory category = ProductCategory.ThucPham;

        [Header("Giá bán & Đơn vị")]
        [Tooltip("Đơn giá bán tính theo VNĐ")]
        [Min(0f)]
        public float unitPrice = 10000f;

        [Tooltip("Đơn vị tính (Hộp, Chai, Lon, Túi, Vỉ, Trái...)")]
        public string unitName = "Hộp";

        [TextArea(2, 4)]
        [Tooltip("Mô tả chi tiết sản phẩm")]
        public string description = "Sản phẩm chất lượng cao tại VR Supermarket.";

        [Header("Hình ảnh & Mô hình 3D")]
        [Tooltip("Hình ảnh đại diện hiển thị trên UI (nếu có)")]
        public Sprite productIcon;

        [Tooltip("Prefab 3D tương tác VR của sản phẩm")]
        public GameObject productPrefab;

        [Tooltip("Kiểu dáng mô hình 3D")]
        public ProductVisualShape visualShape = ProductVisualShape.CartonBox;

        [Tooltip("Màu sắc nhận diện chính của bao bì")]
        public Color primaryColor = Color.white;

        [Tooltip("Màu sắc nhấn phụ của bao bì")]
        public Color accentColor = new Color(0.2f, 0.6f, 1f);

        [Tooltip("Kích thước vật lý thực tế (mét) trong không gian VR")]
        public Vector3 worldDimensions = new Vector3(0.10f, 0.18f, 0.08f);

        [Tooltip("Khối lượng vật lý (kg) cho Rigidbody")]
        [Range(0.05f, 5f)]
        public float massKg = 0.35f;

        /// <summary>
        /// Định dạng giá tiền theo chuẩn tiền tệ Việt Nam (ví dụ: 32.000 đ).
        /// </summary>
        public string GetFormattedPrice()
        {
            return string.Format("{0:N0} đ", unitPrice).Replace(",", ".");
        }

        /// <summary>
        /// Trả về tên khu vực trưng bày bằng tiếng Việt.
        /// </summary>
        public string GetCategoryDisplayName()
        {
            switch (category)
            {
                case ProductCategory.ThucPham:
                    return "Thực phẩm";
                case ProductCategory.DoUong:
                    return "Đồ uống";
                case ProductCategory.BanhKeo:
                    return "Bánh kẹo";
                case ProductCategory.DoGiaDung:
                    return "Đồ gia dụng";
                default:
                    return "Khác";
            }
        }
    }
}
