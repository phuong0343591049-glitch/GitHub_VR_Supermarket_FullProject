using System;
using System.Collections.Generic;
using UnityEngine;

namespace VRSupermarket
{
    /// <summary>
    /// Lưu thông tin một dòng mặt hàng trong giỏ hàng (Shopping Cart).
    /// Quản lý danh sách InstanceID của từng vật thể 3D thực tế để chống tính trùng tuyệt đối.
    /// </summary>
    [Serializable]
    public class CartItem
    {
        [Tooltip("Dữ liệu gốc của mặt hàng")]
        public ProductData productData;

        [Tooltip("Số lượng thực tế đang nằm trong giỏ")]
        public int quantity;

        // Lưu danh sách định danh duy nhất của từng hộp/chai vật lý đang nằm trong giỏ
        [SerializeField]
        private List<int> physicalInstanceIds = new List<int>();

        // Lưu tham chiếu trực tiếp đến các ProductInteraction để có thể trả hàng về kệ khi xóa trên UI
        [NonSerialized]
        private readonly List<ProductInteraction> physicalProducts = new List<ProductInteraction>();

        /// <summary>
        /// Mã sản phẩm an toàn không gây lỗi NullReferenceException.
        /// </summary>
        public string ProductId => productData != null ? productData.productId : string.Empty;

        /// <summary>
        /// Tên sản phẩm hiển thị.
        /// </summary>
        public string ProductName => productData != null ? productData.productName : "Không xác định";

        /// <summary>
        /// Đơn giá một sản phẩm.
        /// </summary>
        public float UnitPrice => productData != null ? productData.unitPrice : 0f;

        /// <summary>
        /// Thành tiền = Đơn giá x Số lượng.
        /// </summary>
        public float SubTotal => UnitPrice * Mathf.Max(0, quantity);

        public IReadOnlyList<ProductInteraction> PhysicalProducts => physicalProducts;

        public CartItem(ProductData data)
        {
            productData = data;
            quantity = 0;
        }

        /// <summary>
        /// Kiểm tra xem vật thể sản phẩm cụ thể này đã được tính trong dòng giỏ hàng chưa.
        /// </summary>
        public bool ContainsInstance(int instanceId)
        {
            return physicalInstanceIds.Contains(instanceId);
        }

        /// <summary>
        /// Thêm một thực thể sản phẩm vật lý vào dòng giỏ hàng (nếu chưa tồn tại).
        /// Trả về true nếu thêm mới thành công, false nếu đã có sẵn (chống tính trùng).
        /// </summary>
        public bool AddPhysicalProduct(ProductInteraction product)
        {
            if (product == null)
            {
                return false;
            }

            int id = product.UniqueInstanceId;
            if (physicalInstanceIds.Contains(id))
            {
                return false;
            }

            physicalInstanceIds.Add(id);
            if (!physicalProducts.Contains(product))
            {
                physicalProducts.Add(product);
            }

            quantity = physicalInstanceIds.Count;
            return true;
        }

        /// <summary>
        /// Gỡ một thực thể sản phẩm vật lý khỏi dòng giỏ hàng khi người chơi nhấc ra ngoài.
        /// </summary>
        public bool RemovePhysicalProduct(ProductInteraction product)
        {
            if (product == null)
            {
                return false;
            }

            int id = product.UniqueInstanceId;
            bool removed = physicalInstanceIds.Remove(id);
            physicalProducts.Remove(product);
            quantity = physicalInstanceIds.Count;
            return removed;
        }

        /// <summary>
        /// Lấy ra 1 sản phẩm cuối cùng trong danh sách để hỗ trợ nút "Xóa 1" trên giao diện Giỏ hàng.
        /// </summary>
        public ProductInteraction PopLastPhysicalProduct()
        {
            for (int i = physicalProducts.Count - 1; i >= 0; i--)
            {
                ProductInteraction item = physicalProducts[i];
                physicalProducts.RemoveAt(i);
                if (item != null)
                {
                    physicalInstanceIds.Remove(item.UniqueInstanceId);
                    quantity = physicalInstanceIds.Count;
                    return item;
                }
            }

            if (physicalInstanceIds.Count > 0)
            {
                physicalInstanceIds.RemoveAt(physicalInstanceIds.Count - 1);
            }

            quantity = physicalInstanceIds.Count;
            return null;
        }

        /// <summary>
        /// Định dạng thành tiền sang chuỗi VNĐ (ví dụ: 64.000 đ).
        /// </summary>
        public string GetFormattedSubTotal()
        {
            return string.Format("{0:N0} đ", SubTotal).Replace(",", ".");
        }
    }
}
