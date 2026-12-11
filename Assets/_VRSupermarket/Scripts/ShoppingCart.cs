using System;
using System.Collections.Generic;
using UnityEngine;

namespace VRSupermarket
{
    /// <summary>
    /// Quản lý hệ thống Giỏ Đựng Hàng (Shopping Cart) trong VR:
    /// - Tự động phát hiện khi người chơi bỏ hàng vào lòng giỏ hoặc nhấc ra ngoài.
    /// - Chống tính trùng 100% bằng InstanceID + bộ đếm Collider + vùng đệm (hysteresis bounds)
    ///   ngay cả khi sản phẩm bị xóc nảy hoặc nhấc lên đặt xuống trong lòng giỏ.
    /// - Tự động cộng tổng tiền, hỗ trợ xóa sản phẩm trực tiếp từ màn hình giỏ hàng.
    /// </summary>
    public class ShoppingCart : MonoBehaviour
    {
        public static ShoppingCart Instance { get; private set; }

        [Header("Cấu hình vùng chứa hàng (Trigger)")]
        [Tooltip("BoxCollider có bật IsTrigger nằm trong lòng giỏ hàng")]
        [SerializeField] private BoxCollider basketTriggerCollider;

        [Tooltip("Gốc di chuyển của toàn bộ xe đẩy / giỏ hàng")]
        [SerializeField] private Transform cartRootTransform;

        [Tooltip("Khoảng đệm (mét) phía trên miệng giỏ để nhấc nhẹ hoặc lắc giỏ không bị nhảy số lượng")]
        [SerializeField] private float exitGraceMargin = 0.08f;

        [Header("Chế độ xe đẩy đi theo người chơi")]
        [Tooltip("Nếu bật, xe đẩy tự động di chuyển mượt theo bên cạnh người chơi khi đi xa")]
        public bool autoFollowPlayer;

        [SerializeField] private float followDistance = 1.15f;
        [SerializeField] private float followLerpSpeed = 3.5f;

        // Danh sách các dòng hàng hiện có trong giỏ (hiển thị trên Inspector để dễ kiểm tra)
        [SerializeField] private List<CartItem> cartItems = new List<CartItem>();

        // Tra cứu nhanh CartItem theo mã sản phẩm (ProductId)
        private readonly Dictionary<string, CartItem> itemsByProductId = new Dictionary<string, CartItem>();

        // Lưu toàn bộ thực thể vật lý đã đăng ký trong giỏ (Chống tính trùng tuyệt đối)
        private readonly Dictionary<int, ProductInteraction> activeProductsInCart = new Dictionary<int, ProductInteraction>();

        // Đếm số lượng Collider con của cùng 1 sản phẩm đang chạm vào vùng Trigger
        private readonly Dictionary<int, int> triggerOverlapCount = new Dictionary<int, int>();

        private Vector3 lastCartPosition;
        private Vector3 initialCartPosition;
        private Quaternion initialCartRotation;

        /// <summary>
        /// Sự kiện phát ra mỗi khi danh sách giỏ hàng hoặc tổng tiền thay đổi.
        /// </summary>
        public event Action OnCartChanged;

        public IReadOnlyList<CartItem> Items => cartItems;

        /// <summary>
        /// Tổng số đơn vị hàng hóa hiện có trong giỏ.
        /// </summary>
        public int TotalItemCount
        {
            get
            {
                int total = 0;
                for (int i = 0; i < cartItems.Count; i++)
                {
                    total += cartItems[i].quantity;
                }
                return total;
            }
        }

        /// <summary>
        /// Tổng tiền tạm tính của toàn bộ sản phẩm trong giỏ (VNĐ).
        /// </summary>
        public float TotalAmount
        {
            get
            {
                float sum = 0f;
                for (int i = 0; i < cartItems.Count; i++)
                {
                    sum += cartItems[i].SubTotal;
                }
                return sum;
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;

            if (basketTriggerCollider == null)
            {
                basketTriggerCollider = GetComponent<BoxCollider>();
            }

            if (basketTriggerCollider != null)
            {
                basketTriggerCollider.isTrigger = true;
            }

            if (cartRootTransform == null)
            {
                cartRootTransform = transform.parent != null ? transform.parent : transform;
            }

            initialCartPosition = cartRootTransform.position;
            initialCartRotation = cartRootTransform.rotation;
            lastCartPosition = cartRootTransform.position;
        }

        private void LateUpdate()
        {
            HandleAutoFollowIfEnabled();
            CarryContainedProductsWithCart();
            CleanupRemovedOrOutOfBoundsProducts();
        }

        public void ConfigureReferences(Transform rootTransform, BoxCollider triggerCol)
        {
            cartRootTransform = rootTransform != null ? rootTransform : transform;
            basketTriggerCollider = triggerCol;
            if (basketTriggerCollider != null)
            {
                basketTriggerCollider.isTrigger = true;
            }

            initialCartPosition = cartRootTransform.position;
            initialCartRotation = cartRootTransform.rotation;
            lastCartPosition = cartRootTransform.position;
        }

        private void OnTriggerEnter(Collider other)
        {
            ProductInteraction product = ResolveProduct(other);
            if (product == null || product.productData == null)
            {
                return;
            }

            int instanceId = product.UniqueInstanceId;
            if (triggerOverlapCount.TryGetValue(instanceId, out int count))
            {
                triggerOverlapCount[instanceId] = count + 1;
            }
            else
            {
                triggerOverlapCount[instanceId] = 1;
            }

            // Nếu đúng hộp sản phẩm này đã nằm trong giỏ rồi -> KHÔNG tính trùng
            if (activeProductsInCart.ContainsKey(instanceId))
            {
                return;
            }

            RegisterProductIntoCart(product);
        }

        private void OnTriggerExit(Collider other)
        {
            ProductInteraction product = ResolveProduct(other);
            if (product == null)
            {
                return;
            }

            int instanceId = product.UniqueInstanceId;
            if (!triggerOverlapCount.TryGetValue(instanceId, out int count))
            {
                return;
            }

            count--;
            if (count > 0)
            {
                triggerOverlapCount[instanceId] = count;
                return;
            }

            triggerOverlapCount.Remove(instanceId);

            // Chỉ xóa khỏi giỏ khi sản phẩm thực sự đã rời khỏi vùng đệm lòng giỏ
            // (Ngăn lỗi nhấc nhẹ sản phẩm lên đặt xuống ngay trong giỏ bị tính lại 2 lần)
            if (!IsInsideExtendedBasketBounds(product.transform.position))
            {
                UnregisterProductFromCart(product, playSound: true);
            }
        }

        private static ProductInteraction ResolveProduct(Collider col)
        {
            if (col == null)
            {
                return null;
            }

            ProductInteraction prod = col.GetComponent<ProductInteraction>();
            if (prod == null)
            {
                prod = col.GetComponentInParent<ProductInteraction>();
            }
            return prod;
        }

        private bool IsInsideExtendedBasketBounds(Vector3 worldPos)
        {
            if (basketTriggerCollider == null)
            {
                return false;
            }

            Vector3 localPos = basketTriggerCollider.transform.InverseTransformPoint(worldPos) - basketTriggerCollider.center;
            Vector3 halfExtents = basketTriggerCollider.size * 0.5f + Vector3.one * exitGraceMargin;

            return Mathf.Abs(localPos.x) <= halfExtents.x &&
                   Mathf.Abs(localPos.y) <= halfExtents.y &&
                   Mathf.Abs(localPos.z) <= halfExtents.z;
        }

        /// <summary>
        /// Ghi nhận một vật thể sản phẩm mới vào giỏ hàng.
        /// </summary>
        private void RegisterProductIntoCart(ProductInteraction product)
        {
            if (product == null || product.productData == null)
            {
                return;
            }

            int instanceId = product.UniqueInstanceId;
            if (activeProductsInCart.ContainsKey(instanceId))
            {
                return;
            }

            string code = product.productData.productId;
            if (!itemsByProductId.TryGetValue(code, out CartItem cartItem))
            {
                cartItem = new CartItem(product.productData);
                itemsByProductId[code] = cartItem;
                cartItems.Add(cartItem);
            }

            if (cartItem.AddPhysicalProduct(product))
            {
                activeProductsInCart[instanceId] = product;
                product.IsInCart = true;

                if (SoundManager.Instance != null)
                {
                    SoundManager.Instance.PlayAddToCart(product.transform.position);
                }

                NotifyCartUpdated();
            }
        }

        /// <summary>
        /// Gỡ bỏ một vật thể sản phẩm khỏi giỏ hàng khi người chơi lấy hàng ra.
        /// </summary>
        private void UnregisterProductFromCart(ProductInteraction product, bool playSound)
        {
            if (product == null || product.productData == null)
            {
                return;
            }

            int instanceId = product.UniqueInstanceId;
            if (!activeProductsInCart.Remove(instanceId))
            {
                return;
            }

            triggerOverlapCount.Remove(instanceId);
            product.IsInCart = false;

            string code = product.productData.productId;
            if (itemsByProductId.TryGetValue(code, out CartItem cartItem))
            {
                cartItem.RemovePhysicalProduct(product);
                if (cartItem.quantity <= 0)
                {
                    itemsByProductId.Remove(code);
                    cartItems.Remove(cartItem);
                }
            }

            if (playSound && SoundManager.Instance != null)
            {
                SoundManager.Instance.PlayRemoveFromCart(product.transform.position);
            }

            NotifyCartUpdated();
        }

        /// <summary>
        /// Kiểm tra định kỳ các sản phẩm đã rời vùng đệm giỏ hàng để cập nhật chính xác 100%.
        /// </summary>
        private void CleanupRemovedOrOutOfBoundsProducts()
        {
            if (activeProductsInCart.Count == 0)
            {
                return;
            }

            List<ProductInteraction> toRemove = null;
            foreach (KeyValuePair<int, ProductInteraction> kvp in activeProductsInCart)
            {
                ProductInteraction prod = kvp.Value;
                if (prod == null || !prod.gameObject.activeInHierarchy)
                {
                    if (toRemove == null) toRemove = new List<ProductInteraction>();
                    toRemove.Add(prod);
                    continue;
                }

                // Nếu không còn chạm Trigger và đã ra khỏi vùng đệm giỏ hàng
                if (!triggerOverlapCount.ContainsKey(kvp.Key) && !IsInsideExtendedBasketBounds(prod.transform.position))
                {
                    if (toRemove == null) toRemove = new List<ProductInteraction>();
                    toRemove.Add(prod);
                }
            }

            if (toRemove != null)
            {
                for (int i = 0; i < toRemove.Count; i++)
                {
                    if (toRemove[i] != null)
                    {
                        UnregisterProductFromCart(toRemove[i], playSound: true);
                    }
                }
            }
        }

        /// <summary>
        /// Giữ các sản phẩm đang nằm yên trong giỏ di chuyển êm ái cùng xe đẩy khi người chơi kéo xe.
        /// </summary>
        private void CarryContainedProductsWithCart()
        {
            if (cartRootTransform == null)
            {
                return;
            }

            // Giữ xe đẩy luôn thẳng đứng trên mặt sàn siêu thị
            Vector3 rootPos = cartRootTransform.position;
            if (Mathf.Abs(rootPos.y - initialCartPosition.y) > 0.02f)
            {
                rootPos.y = initialCartPosition.y;
                cartRootTransform.position = rootPos;
            }

            Vector3 euler = cartRootTransform.eulerAngles;
            if (Mathf.Abs(Mathf.DeltaAngle(euler.x, 0f)) > 0.5f || Mathf.Abs(Mathf.DeltaAngle(euler.z, 0f)) > 0.5f)
            {
                cartRootTransform.rotation = Quaternion.Euler(0f, euler.y, 0f);
            }

            Vector3 delta = cartRootTransform.position - lastCartPosition;
            lastCartPosition = cartRootTransform.position;

            if (delta.sqrMagnitude < 0.000001f || activeProductsInCart.Count == 0)
            {
                return;
            }

            foreach (KeyValuePair<int, ProductInteraction> kvp in activeProductsInCart)
            {
                ProductInteraction prod = kvp.Value;
                if (prod != null && !prod.IsHeld)
                {
                    prod.transform.position += delta;
                    if (prod.CachedRigidbody != null && !prod.CachedRigidbody.isKinematic)
                    {
                        prod.CachedRigidbody.velocity = Vector3.zero;
                    }
                }
            }
        }

        private void HandleAutoFollowIfEnabled()
        {
            if (!autoFollowPlayer || cartRootTransform == null || Camera.main == null)
            {
                return;
            }

            Transform cam = Camera.main.transform;
            Vector3 flatForward = new Vector3(cam.forward.x, 0f, cam.forward.z).normalized;
            if (flatForward.sqrMagnitude < 0.01f)
            {
                flatForward = Vector3.forward;
            }

            Vector3 rightOffset = Vector3.Cross(Vector3.up, flatForward) * 0.55f;
            Vector3 targetPos = new Vector3(cam.position.x, initialCartPosition.y, cam.position.z) + flatForward * followDistance + rightOffset;

            float dist = Vector3.Distance(cartRootTransform.position, targetPos);
            if (dist > 0.45f)
            {
                cartRootTransform.position = Vector3.Lerp(cartRootTransform.position, targetPos, Time.deltaTime * followLerpSpeed);
                cartRootTransform.rotation = Quaternion.Slerp(cartRootTransform.rotation, Quaternion.LookRotation(flatForward, Vector3.up), Time.deltaTime * followLerpSpeed);
            }
        }

        /// <summary>
        /// Triệu hồi xe đẩy đến ngay trước mặt người chơi (rất tiện lợi trong môi trường VR).
        /// </summary>
        public void SummonCartToPlayer()
        {
            if (cartRootTransform == null || Camera.main == null)
            {
                return;
            }

            Transform cam = Camera.main.transform;
            Vector3 flatForward = new Vector3(cam.forward.x, 0f, cam.forward.z).normalized;
            if (flatForward.sqrMagnitude < 0.01f)
            {
                flatForward = Vector3.forward;
            }

            Vector3 targetPos = new Vector3(cam.position.x, initialCartPosition.y, cam.position.z) + flatForward * 1.05f;
            targetPos.x = Mathf.Clamp(targetPos.x, -10.5f, 10.5f);
            targetPos.z = Mathf.Clamp(targetPos.z, -8.5f, 8.5f);

            Vector3 delta = targetPos - cartRootTransform.position;
            cartRootTransform.SetPositionAndRotation(targetPos, Quaternion.LookRotation(flatForward, Vector3.up));
            lastCartPosition = cartRootTransform.position;

            // Di chuyển toàn bộ hàng hóa bên trong đi theo xe đẩy ngay lập tức
            foreach (KeyValuePair<int, ProductInteraction> kvp in activeProductsInCart)
            {
                if (kvp.Value != null && !kvp.Value.IsHeld)
                {
                    kvp.Value.transform.position += delta;
                    if (kvp.Value.CachedRigidbody != null)
                    {
                        kvp.Value.CachedRigidbody.velocity = Vector3.zero;
                        kvp.Value.CachedRigidbody.angularVelocity = Vector3.zero;
                    }
                }
            }

            if (SoundManager.Instance != null)
            {
                SoundManager.Instance.PlayUIClick();
            }
        }

        /// <summary>
        /// Xóa 1 đơn vị sản phẩm khỏi giỏ hàng từ nút "Xóa" trên UI và trả sản phẩm đó về lại kệ hàng.
        /// </summary>
        public void RemoveOneProductById(string productId)
        {
            if (string.IsNullOrEmpty(productId) || !itemsByProductId.TryGetValue(productId, out CartItem item))
            {
                return;
            }

            ProductInteraction prod = item.PopLastPhysicalProduct();
            if (prod != null)
            {
                activeProductsInCart.Remove(prod.UniqueInstanceId);
                triggerOverlapCount.Remove(prod.UniqueInstanceId);
                prod.ReturnToShelf();
            }

            if (item.quantity <= 0)
            {
                itemsByProductId.Remove(productId);
                cartItems.Remove(item);
            }

            if (SoundManager.Instance != null)
            {
                SoundManager.Instance.PlayRemoveFromCart(transform.position);
            }

            NotifyCartUpdated();
        }

        /// <summary>
        /// Làm trống giỏ hàng và trả toàn bộ sản phẩm về kệ (dùng khi Chơi lại) hoặc ẩn đi sau khi Thanh toán.
        /// </summary>
        public void ClearCart(bool returnProductsToShelf)
        {
            List<ProductInteraction> productsCopy = new List<ProductInteraction>(activeProductsInCart.Values);
            activeProductsInCart.Clear();
            triggerOverlapCount.Clear();
            itemsByProductId.Clear();
            cartItems.Clear();

            for (int i = 0; i < productsCopy.Count; i++)
            {
                ProductInteraction prod = productsCopy[i];
                if (prod == null) continue;

                prod.IsInCart = false;
                if (returnProductsToShelf)
                {
                    prod.ReturnToShelf();
                }
            }

            if (returnProductsToShelf && cartRootTransform != null)
            {
                cartRootTransform.SetPositionAndRotation(initialCartPosition, initialCartRotation);
                lastCartPosition = initialCartPosition;
            }

            NotifyCartUpdated();
        }

        /// <summary>
        /// Lấy số lượng hiện tại của một mã sản phẩm trong giỏ (phục vụ kiểm tra Nhiệm vụ).
        /// </summary>
        public int GetQuantityOfProduct(string productId)
        {
            if (!string.IsNullOrEmpty(productId) && itemsByProductId.TryGetValue(productId, out CartItem item))
            {
                return item.quantity;
            }
            return 0;
        }

        public string GetFormattedTotalAmount()
        {
            return string.Format("{0:N0} đ", TotalAmount).Replace(",", ".");
        }

        private void NotifyCartUpdated()
        {
            OnCartChanged?.Invoke();
        }
    }
}
