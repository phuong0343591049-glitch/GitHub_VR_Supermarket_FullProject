using TMPro;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VRSupermarket
{
    /// <summary>
    /// Gắn trên mỗi sản phẩm 3D trong siêu thị.
    /// Kết hợp Rigidbody + Collider + XRGrabInteractable để hỗ trợ cầm, thả, di chuyển, xoay bằng tay VR
    /// và hiển thị nhãn giá nổi trực quan khi trỏ tay vào sản phẩm.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(XRGrabInteractable))]
    public class ProductInteraction : MonoBehaviour
    {
        [Header("Dữ liệu sản phẩm")]
        [Tooltip("Tham chiếu đến ScriptableObject chứa thông tin giá, mã, tên mặt hàng")]
        public ProductData productData;

        [Header("Hiển thị nhãn nổi khi trỏ tay (Hover Tooltip)")]
        [SerializeField] private GameObject hoverLabelRoot;
        [SerializeField] private TMP_Text hoverLabelText;

        private Rigidbody rb;
        private XRGrabInteractable grabInteractable;

        // Lưu vị trí gốc trên kệ hàng để có thể trả sản phẩm về kệ khi xóa khỏi giỏ hoặc chơi lại
        private Vector3 initialShelfPosition;
        private Quaternion initialShelfRotation;
        private Transform initialParent;
        private bool hasRecordedShelfTransform;

        /// <summary>
        /// Định danh duy nhất của từng hộp/chai vật lý cụ thể trên kệ (dùng chống tính trùng trong giỏ hàng).
        /// </summary>
        public int UniqueInstanceId => gameObject.GetInstanceID();

        /// <summary>
        /// Trạng thái sản phẩm hiện có đang được cầm trên tay người chơi hay không.
        /// </summary>
        public bool IsHeld { get; private set; }

        /// <summary>
        /// Trạng thái sản phẩm hiện có đang nằm trong giỏ hàng hay không.
        /// </summary>
        public bool IsInCart { get; set; }

        public Rigidbody CachedRigidbody => rb;
        public XRGrabInteractable GrabInteractable => grabInteractable;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            grabInteractable = GetComponent<XRGrabInteractable>();

            ConfigurePhysicsAndXR();
            RecordShelfTransformIfNeeded();

            if (hoverLabelRoot != null)
            {
                hoverLabelRoot.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (grabInteractable != null)
            {
                grabInteractable.selectEntered.AddListener(OnGrabbedByVR);
                grabInteractable.selectExited.AddListener(OnReleasedByVR);
                grabInteractable.hoverEntered.AddListener(OnHoverEnterVR);
                grabInteractable.hoverExited.AddListener(OnHoverExitVR);
            }
        }

        private void OnDisable()
        {
            if (grabInteractable != null)
            {
                grabInteractable.selectEntered.RemoveListener(OnGrabbedByVR);
                grabInteractable.selectExited.RemoveListener(OnReleasedByVR);
                grabInteractable.hoverEntered.RemoveListener(OnHoverEnterVR);
                grabInteractable.hoverExited.RemoveListener(OnHoverExitVR);
            }
        }

        private void Start()
        {
            RefreshHoverLabelText();
            if (ShoppingManager.Instance != null)
            {
                ShoppingManager.Instance.RegisterSceneProduct(this);
            }
        }

        private void LateUpdate()
        {
            // Giữ cho nhãn giá nổi luôn quay mặt về phía Camera người chơi để dễ đọc trong VR
            if (hoverLabelRoot != null && hoverLabelRoot.activeSelf && Camera.main != null)
            {
                Vector3 dir = hoverLabelRoot.transform.position - Camera.main.transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.001f)
                {
                    hoverLabelRoot.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                }
            }
        }

        /// <summary>
        /// Cấu hình thông số vật lý và tương tác XR tối ưu chống xuyên vật thể khi vung tay nhanh.
        /// </summary>
        private void ConfigurePhysicsAndXR()
        {
            if (rb != null)
            {
                rb.mass = productData != null ? Mathf.Max(0.05f, productData.massKg) : 0.35f;
                rb.drag = 0.5f;
                rb.angularDrag = 0.8f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }

            if (grabInteractable != null)
            {
                // Cho phép cầm đúng điểm chạm tay và xoay tự nhiên theo cổ tay VR
                grabInteractable.useDynamicAttach = true;
                grabInteractable.matchAttachPosition = true;
                grabInteractable.matchAttachRotation = true;
                grabInteractable.movementType = XRBaseInteractable.MovementType.VelocityTracking;
                grabInteractable.throwOnDetach = true;
            }
        }

        public void RecordShelfTransformIfNeeded()
        {
            if (hasRecordedShelfTransform)
            {
                return;
            }

            initialShelfPosition = transform.position;
            initialShelfRotation = transform.rotation;
            initialParent = transform.parent;
            hasRecordedShelfTransform = true;
        }

        public void OverrideShelfSpawnPoint(Vector3 pos, Quaternion rot, Transform parentTransform)
        {
            initialShelfPosition = pos;
            initialShelfRotation = rot;
            initialParent = parentTransform;
            hasRecordedShelfTransform = true;
        }

        public void BindHoverUI(GameObject rootObj, TMP_Text label)
        {
            hoverLabelRoot = rootObj;
            hoverLabelText = label;
            RefreshHoverLabelText();
            if (hoverLabelRoot != null)
            {
                hoverLabelRoot.SetActive(false);
            }
        }

        public void RefreshHoverLabelText()
        {
            if (hoverLabelText != null && productData != null)
            {
                hoverLabelText.text = $"{productData.productName}\n<color=#FFE066>{productData.GetFormattedPrice()}</color>";
            }
        }

        private void OnGrabbedByVR(SelectEnterEventArgs args)
        {
            NotifyPickedUp();
            SendControllerHaptics(0.35f, 0.08f);
        }

        private void OnReleasedByVR(SelectExitEventArgs args)
        {
            NotifyReleased();
            SendControllerHaptics(0.15f, 0.04f);
        }

        private void OnHoverEnterVR(HoverEnterEventArgs args)
        {
            SetHoverState(true);
        }

        private void OnHoverExitVR(HoverExitEventArgs args)
        {
            if (!IsHeld)
            {
                SetHoverState(false);
            }
        }

        /// <summary>
        /// Dùng chung cho cả tương tác tay VR và chế độ giả lập chuột trên máy tính.
        /// </summary>
        public void NotifyPickedUp()
        {
            IsHeld = true;
            SetHoverState(true);

            if (SoundManager.Instance != null)
            {
                SoundManager.Instance.PlayGrabProduct(transform.position, 1.05f);
            }
        }

        /// <summary>
        /// Xử lý khi người chơi thả sản phẩm khỏi tay.
        /// </summary>
        public void NotifyReleased()
        {
            IsHeld = false;
            SetHoverState(false);

            if (SoundManager.Instance != null && !IsInCart)
            {
                SoundManager.Instance.PlayGrabProduct(transform.position, 0.85f);
            }
        }

        public void SetHoverState(bool visible)
        {
            if (hoverLabelRoot != null)
            {
                RefreshHoverLabelText();
                hoverLabelRoot.SetActive(visible);
            }
        }

        /// <summary>
        /// Đưa sản phẩm quay trở lại đúng vị trí ban đầu trên kệ siêu thị (khi bấm Xóa khỏi giỏ hoặc Reset).
        /// </summary>
        public void ReturnToShelf()
        {
            IsHeld = false;
            IsInCart = false;
            SetHoverState(false);

            if (grabInteractable != null && grabInteractable.isSelected && grabInteractable.interactionManager != null)
            {
                var interactor = grabInteractable.firstInteractorSelecting;
                if (interactor != null)
                {
                    grabInteractable.interactionManager.SelectExit(interactor, grabInteractable);
                }
            }

            if (initialParent != null)
            {
                transform.SetParent(initialParent, true);
            }

            if (rb != null)
            {
                rb.isKinematic = false;
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }

            transform.SetPositionAndRotation(initialShelfPosition, initialShelfRotation);
            gameObject.SetActive(true);
        }

        /// <summary>
        /// Rung nhẹ bộ điều khiển VR hai bên tay để tăng cảm giác chạm thực tế.
        /// </summary>
        private static void SendControllerHaptics(float amplitude, float duration)
        {
            UnityEngine.XR.InputDevice left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            if (left.isValid)
            {
                left.SendHapticImpulse(0u, amplitude, duration);
            }

            UnityEngine.XR.InputDevice right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            if (right.isValid)
            {
                right.SendHapticImpulse(0u, amplitude, duration);
            }
        }
    }
}
