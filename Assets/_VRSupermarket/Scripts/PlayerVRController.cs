using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

namespace VRSupermarket
{
    /// <summary>
    /// Quản lý nhân vật người chơi VR (XR Origin + Hai tay cầm Trái/Phải):
    /// - Chuyển đổi linh hoạt giữa Continuous Move / Teleportation.
    /// - Chuyển đổi linh hoạt giữa Snap Turn / Smooth Turn.
    /// - Nút bấm nhanh mở Pause Menu, bật/tắt Danh sách mua sắm, gọi Giỏ hàng lại gần.
    /// - Tích hợp sẵn Chế độ Demo PC (Chuột + WASD + Click/E) tự động kích hoạt khi chưa cắm kính VR,
    ///   đảm bảo sinh viên luôn chạy thử và thuyết trình đồ án trơn tru trên mọi máy tính.
    /// </summary>
    public class PlayerVRController : MonoBehaviour
    {
        public static PlayerVRController Instance { get; private set; }

        [Header("Thành phần XR Origin & Camera")]
        public XROrigin xrOrigin;
        public Camera vrCamera;
        public Transform leftHandTransform;
        public Transform rightHandTransform;

        [Header("Bộ điều khiển di chuyển & xoay VR")]
        public ContinuousMoveProvider continuousMoveProvider;
        public TeleportationProvider teleportationProvider;
        public SnapTurnProvider snapTurnProvider;
        public ContinuousTurnProvider smoothTurnProvider;
        public List<ControllerInputActionManager> controllerManagers = new List<ControllerInputActionManager>();

        [Header("Tùy chọn điều khiển VR hiện tại")]
        [Tooltip("True: Di chuyển mượt bằng Joystick (Continuous Move) | False: Dịch chuyển tức thời (Teleportation)")]
        public bool useContinuousMove = true;

        [Tooltip("True: Xoay mượt (Smooth Turn) | False: Xoay theo góc cố định (Snap Turn)")]
        public bool useSmoothTurn = false;

        [Header("Chế độ Giả lập Demo trên Máy tính (Khi không đeo kính VR)")]
        [Tooltip("Cho phép điều khiển bằng WASD + Chuột phải xoay góc nhìn + Chuột trái/Phím E cầm thả hàng")]
        public bool enableDesktopFallbackMode = true;
        [SerializeField] private float desktopMoveSpeed = 3.6f;
        [SerializeField] private float desktopLookSensitivity = 0.18f;
        [SerializeField] private float desktopInteractRange = 3.5f;

        private Vector3 spawnPosition;
        private Quaternion spawnRotation;

        // Trạng thái nút bấm tay cầm VR để bắt sườn lên (rising edge)
        private bool prevMenuPressed;
        private bool prevCartSummonPressed;
        private bool prevListTogglePressed;

        // Biến phục vụ chế độ Demo PC
        private float desktopPitch;
        private ProductInteraction desktopHeldProduct;
        private float desktopHoldDistance = 0.75f;
        private ProductInteraction lastHoveredDesktopProduct;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            AutoDiscoverXRComponents();

            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
        }

        private void Start()
        {
            ApplyLocomotionAndTurnSettings();
        }

        private void Update()
        {
            HandleVRControllerShortcuts();

            if (enableDesktopFallbackMode && !IsVRHeadsetActivelyTracking())
            {
                HandleDesktopDemoControls();
            }
        }

        private void OnGUI()
        {
            if (!enableDesktopFallbackMode || IsVRHeadsetActivelyTracking())
            {
                return;
            }

            // Hiển thị thanh nhắc phím điều khiển gọn gàng ở cạnh dưới màn hình khi chạy Demo trên máy tính
            GUIStyle barStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 14,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };

            float barWidth = Mathf.Min(Screen.width - 20f, 960f);
            Rect barRect = new Rect((Screen.width - barWidth) * 0.5f, Screen.height - 38f, barWidth, 30f);

            string holdHint = desktopHeldProduct != null && desktopHeldProduct.productData != null
                ? $"ĐANG CẦM: {desktopHeldProduct.productData.productName} — Đưa vào lòng GIỎ HÀNG rồi bấm [Chuột Trái / E] để thả | [R] Xoay | [Lăn chuột] Xa/Gần"
                : "[WASD] Di chuyển  |  [Giữ Chuột Phải] Xoay góc nhìn  |  [Chuột Trái / E] Nhặt hàng & Bấm nút UI  |  [C] Gọi Giỏ Hàng  |  [Esc] Menu";

            GUI.Box(barRect, holdHint, barStyle);
        }

        /// <summary>
        /// Tự động tìm kiếm đầy đủ các thành phần con trong XR Origin để tránh lỗi thiếu tham chiếu.
        /// </summary>
        public void AutoDiscoverXRComponents()
        {
            if (xrOrigin == null)
            {
                xrOrigin = GetComponent<XROrigin>();
                if (xrOrigin == null) xrOrigin = FindObjectOfType<XROrigin>();
            }

            if (vrCamera == null)
            {
                vrCamera = xrOrigin != null && xrOrigin.Camera != null ? xrOrigin.Camera : Camera.main;
            }

            if (continuousMoveProvider == null)
            {
                continuousMoveProvider = GetComponentInChildren<ContinuousMoveProvider>(true);
            }

            if (teleportationProvider == null)
            {
                teleportationProvider = GetComponentInChildren<TeleportationProvider>(true);
            }

            if (snapTurnProvider == null)
            {
                snapTurnProvider = GetComponentInChildren<SnapTurnProvider>(true);
            }

            if (smoothTurnProvider == null)
            {
                smoothTurnProvider = GetComponentInChildren<ContinuousTurnProvider>(true);
            }

            if (controllerManagers == null || controllerManagers.Count == 0)
            {
                controllerManagers = new List<ControllerInputActionManager>(
                    GetComponentsInChildren<ControllerInputActionManager>(true));
            }

            if (leftHandTransform == null || rightHandTransform == null)
            {
                Transform[] children = GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < children.Length; i++)
                {
                    string n = children[i].name;
                    if (leftHandTransform == null && n.Contains("Left Controller"))
                    {
                        leftHandTransform = children[i];
                    }
                    else if (rightHandTransform == null && n.Contains("Right Controller"))
                    {
                        rightHandTransform = children[i];
                    }
                }
            }
        }

        /// <summary>
        /// Áp dụng thiết lập Continuous Move / Teleportation và Snap Turn / Smooth Turn lên hệ thống XR.
        /// </summary>
        public void ApplyLocomotionAndTurnSettings()
        {
            AutoDiscoverXRComponents();

            if (continuousMoveProvider != null)
            {
                continuousMoveProvider.enabled = useContinuousMove;
            }

            if (teleportationProvider != null)
            {
                teleportationProvider.enabled = true;
            }

            if (snapTurnProvider != null)
            {
                snapTurnProvider.enabled = !useSmoothTurn;
            }

            if (smoothTurnProvider != null)
            {
                smoothTurnProvider.enabled = useSmoothTurn;
            }

            for (int i = 0; i < controllerManagers.Count; i++)
            {
                ControllerInputActionManager mgr = controllerManagers[i];
                if (mgr != null)
                {
                    mgr.smoothMotionEnabled = useContinuousMove;
                    mgr.smoothTurnEnabled = useSmoothTurn;
                }
            }
        }

        public void ToggleMoveMode()
        {
            useContinuousMove = !useContinuousMove;
            ApplyLocomotionAndTurnSettings();
        }

        public void ToggleTurnMode()
        {
            useSmoothTurn = !useSmoothTurn;
            ApplyLocomotionAndTurnSettings();
        }

        /// <summary>
        /// Đưa người chơi trở về vị trí cửa ra vào siêu thị.
        /// </summary>
        public void ResetPlayerToEntrance()
        {
            ReleaseDesktopHeldProduct();
            transform.SetPositionAndRotation(spawnPosition, spawnRotation);
            desktopPitch = 0f;
            if (vrCamera != null && !IsVRHeadsetActivelyTracking())
            {
                vrCamera.transform.localRotation = Quaternion.identity;
            }
        }

        /// <summary>
        /// Kiểm tra xem kính thực tế ảo OpenXR có đang đeo và theo dõi chuyển động hay không.
        /// </summary>
        public bool IsVRHeadsetActivelyTracking()
        {
            UnityEngine.XR.InputDevice headDevice = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (!headDevice.isValid)
            {
                return false;
            }

            if (headDevice.TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked, out bool tracked))
            {
                return tracked;
            }

            return true;
        }

        /// <summary>
        /// Đọc phím tắt trên hai tay cầm VR:
        /// - Nút Menu tay trái: Mở/đóng Pause Menu
        /// - Nút Secondary (B) tay phải: Gọi giỏ hàng đến gần
        /// - Nút Primary (X) tay trái: Bật/tắt bảng Danh sách mua sắm
        /// </summary>
        private void HandleVRControllerShortcuts()
        {
            UnityEngine.XR.InputDevice leftCtrl = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            UnityEngine.XR.InputDevice rightCtrl = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);

            bool menuPressed = false;
            if (leftCtrl.isValid && leftCtrl.TryGetFeatureValue(UnityEngine.XR.CommonUsages.menuButton, out bool mBtn))
            {
                menuPressed = mBtn;
            }

            if (menuPressed && !prevMenuPressed && GameManager.Instance != null)
            {
                GameManager.Instance.TogglePauseMenu();
            }
            prevMenuPressed = menuPressed;

            bool summonPressed = false;
            if (rightCtrl.isValid && rightCtrl.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton, out bool bBtn))
            {
                summonPressed = bBtn;
            }

            if (summonPressed && !prevCartSummonPressed && ShoppingCart.Instance != null)
            {
                ShoppingCart.Instance.SummonCartToPlayer();
            }
            prevCartSummonPressed = summonPressed;

            bool listPressed = false;
            if (leftCtrl.isValid && leftCtrl.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool xBtn))
            {
                listPressed = xBtn;
            }

            if (listPressed && !prevListTogglePressed && UIManager.Instance != null)
            {
                UIManager.Instance.ToggleShoppingListPanel();
            }
            prevListTogglePressed = listPressed;
        }

        /// <summary>
        /// Hỗ trợ điều khiển trực tiếp trên máy tính khi kiểm thử không đeo kính VR:
        /// - WASD: Di chuyển | Giữ Chuột Phải: Xoay camera
        /// - Chuột Trái / Phím E: Cầm/thả sản phẩm hoặc bấm nút UI World Space
        /// - Con lăn chuột / Phím R: Đẩy xa - kéo gần / Xoay sản phẩm đang cầm
        /// - Phím C: Gọi xe đẩy lại gần | Phím Tab: Ẩn/hiện danh sách mua sắm | Phím Esc: Tạm dừng
        /// </summary>
        private void HandleDesktopDemoControls()
        {
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (kb == null || mouse == null || vrCamera == null)
            {
                return;
            }

            // Đảm bảo chiều cao tầm mắt chuẩn người thật (1.62m) khi chạy trên máy tính không có kính
            if (xrOrigin != null && xrOrigin.CameraFloorOffsetObject != null)
            {
                Vector3 offsetPos = xrOrigin.CameraFloorOffsetObject.transform.localPosition;
                if (offsetPos.y < 1.2f)
                {
                    offsetPos.y = 1.62f;
                    xrOrigin.CameraFloorOffsetObject.transform.localPosition = offsetPos;
                }
            }

            // Phím tắt hệ thống
            if (kb.escapeKey.wasPressedThisFrame && GameManager.Instance != null)
            {
                GameManager.Instance.TogglePauseMenu();
            }

            if (kb.cKey.wasPressedThisFrame && ShoppingCart.Instance != null)
            {
                ShoppingCart.Instance.SummonCartToPlayer();
            }

            if (kb.tabKey.wasPressedThisFrame && UIManager.Instance != null)
            {
                UIManager.Instance.ToggleShoppingListPanel();
            }

            // Giữ chuột phải để xoay góc nhìn mượt mà
            if (mouse.rightButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue() * desktopLookSensitivity;
                transform.Rotate(Vector3.up, delta.x, Space.World);
                desktopPitch = Mathf.Clamp(desktopPitch - delta.y, -80f, 80f);
                vrCamera.transform.localEulerAngles = new Vector3(desktopPitch, 0f, 0f);
            }

            // Di chuyển WASD trong không gian siêu thị
            Vector2 moveInput = Vector2.zero;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) moveInput.y += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) moveInput.y -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) moveInput.x += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) moveInput.x -= 1f;

            if (moveInput.sqrMagnitude > 0.01f)
            {
                moveInput.Normalize();
                Vector3 fwd = new Vector3(vrCamera.transform.forward.x, 0f, vrCamera.transform.forward.z).normalized;
                Vector3 right = new Vector3(vrCamera.transform.right.x, 0f, vrCamera.transform.right.z).normalized;
                Vector3 nextPos = transform.position + (fwd * moveInput.y + right * moveInput.x) * (desktopMoveSpeed * Time.unscaledDeltaTime);
                nextPos.x = Mathf.Clamp(nextPos.x, -11.3f, 11.3f);
                nextPos.z = Mathf.Clamp(nextPos.z, -9.3f, 11.5f);
                transform.position = nextPos;
            }

            UpdateDesktopHoverAndHeldProduct(kb, mouse);
        }

        private void UpdateDesktopHoverAndHeldProduct(Keyboard kb, Mouse mouse)
        {
            Ray ray = vrCamera.ScreenPointToRay(mouse.position.ReadValue());

            // Nếu đang cầm sản phẩm trên tay giả lập
            if (desktopHeldProduct != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    desktopHoldDistance = Mathf.Clamp(desktopHoldDistance + Mathf.Sign(scroll) * 0.08f, 0.45f, 1.8f);
                }

                Vector3 targetHoldPos = ray.GetPoint(desktopHoldDistance);
                desktopHeldProduct.transform.position = Vector3.Lerp(desktopHeldProduct.transform.position, targetHoldPos, Time.unscaledDeltaTime * 18f);

                if (kb.rKey.isPressed)
                {
                    desktopHeldProduct.transform.Rotate(Vector3.up, 120f * Time.unscaledDeltaTime, Space.World);
                }

                if (mouse.leftButton.wasPressedThisFrame || kb.eKey.wasPressedThisFrame)
                {
                    ReleaseDesktopHeldProduct();
                }
                return;
            }

            // Hiển thị nhãn giá nổi khi trỏ chuột vào sản phẩm trên kệ
            ProductInteraction hitProduct = null;
            if (Physics.Raycast(ray, out RaycastHit hit, desktopInteractRange, ~0, QueryTriggerInteraction.Ignore))
            {
                hitProduct = hit.collider.GetComponentInParent<ProductInteraction>();
            }

            if (hitProduct != lastHoveredDesktopProduct)
            {
                if (lastHoveredDesktopProduct != null && !lastHoveredDesktopProduct.IsHeld)
                {
                    lastHoveredDesktopProduct.SetHoverState(false);
                }
                if (hitProduct != null)
                {
                    hitProduct.SetHoverState(true);
                }
                lastHoveredDesktopProduct = hitProduct;
            }

            // Phím E hoặc Click chuột trái để cầm sản phẩm
            if (kb.eKey.wasPressedThisFrame && hitProduct != null)
            {
                GrabProductOnDesktop(hitProduct);
                return;
            }

            if (mouse.leftButton.wasPressedThisFrame)
            {
                // Nếu đang trỏ vào nút giao diện UI thì ưu tiên EventSystem xử lý nút UI trước
                if (IsPointerOverUIButton(mouse.position.ReadValue()))
                {
                    return;
                }

                if (hitProduct != null)
                {
                    GrabProductOnDesktop(hitProduct);
                }
            }
        }

        private static bool IsPointerOverUIButton(Vector2 screenPos)
        {
            if (EventSystem.current == null)
            {
                return false;
            }

            PointerEventData eventData = new PointerEventData(EventSystem.current)
            {
                position = screenPos
            };

            List<RaycastResult> results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(eventData, results);
            for (int i = 0; i < results.Count; i++)
            {
                if (results[i].gameObject.GetComponentInParent<Selectable>() != null)
                {
                    return true;
                }
            }

            return false;
        }

        private void GrabProductOnDesktop(ProductInteraction product)
        {
            if (product == null)
            {
                return;
            }

            desktopHeldProduct = product;
            desktopHoldDistance = Mathf.Clamp(Vector3.Distance(vrCamera.transform.position, product.transform.position), 0.55f, 1.35f);

            if (product.CachedRigidbody != null)
            {
                product.CachedRigidbody.useGravity = false;
                product.CachedRigidbody.velocity = Vector3.zero;
                product.CachedRigidbody.angularVelocity = Vector3.zero;
            }

            product.NotifyPickedUp();
        }

        private void ReleaseDesktopHeldProduct()
        {
            if (desktopHeldProduct == null)
            {
                return;
            }

            if (desktopHeldProduct.CachedRigidbody != null)
            {
                desktopHeldProduct.CachedRigidbody.useGravity = true;
                desktopHeldProduct.CachedRigidbody.velocity = Vector3.zero;
            }

            desktopHeldProduct.NotifyReleased();
            desktopHeldProduct = null;
        }
    }
}
