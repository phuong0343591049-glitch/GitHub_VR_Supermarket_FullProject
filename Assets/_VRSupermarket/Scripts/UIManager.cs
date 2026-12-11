using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace VRSupermarket
{
    /// <summary>
    /// Quản lý toàn bộ 9 màn hình giao diện thực tế ảo (World-Space VR Canvas + TextMeshPro):
    /// 1. Main Menu (Menu chính tại sảnh vào)
    /// 2. Start Game (Nhận nhiệm vụ & chọn độ khó)
    /// 3. Instructions (Hướng dẫn điều khiển VR & PC)
    /// 4. Shopping List (Danh sách mua sắm gắn cổ tay / HUD)
    /// 5. Shopping Cart (Màn hình điện tử trên xe đẩy giỏ hàng có nút Xóa từng món)
    /// 6. Checkout (Màn hình POS cảm ứng tại Quầy Thanh Toán)
    /// 7. Invoice (Bảng Hóa Đơn tại Khu vực xuất hóa đơn)
    /// 8. Victory Screen (Màn hình chúc mừng hoàn thành đơn hàng & xếp hạng điểm)
    /// 9. Pause Menu (Menu tạm dừng nổi trước tầm mắt người chơi)
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }

        [Header("1 - 3. Kiosk Sảnh Chính (Main Menu / Start Game / Instructions)")]
        public GameObject mainMenuPanel;
        public GameObject startGamePanel;
        public GameObject instructionsPanel;
        public TMP_Text startGameMissionPreviewText;
        public TMP_Text locomotionStatusText;

        [Header("4. Màn hình Danh sách mua sắm (Shopping List)")]
        public GameObject shoppingListPanel;
        public TMP_Text shoppingListContentText;
        public TMP_Text shoppingListTimerText;

        [Header("5. Màn hình Giỏ hàng thông minh (Shopping Cart UI)")]
        public GameObject shoppingCartPanel;
        public Transform cartRowsContainer;
        public TMP_Text cartEmptyHintText;
        public TMP_Text cartTotalSummaryText;
        public TMP_FontAsset vietnameseFont;

        [Header("6. Màn hình Quầy Thanh Toán (Checkout POS)")]
        public GameObject checkoutPanel;
        public TMP_Text checkoutItemsTableText;
        public TMP_Text checkoutTotalBillText;
        public TMP_Text checkoutStatusBannerText;

        [Header("7. Màn hình Hóa Đơn (Invoice Kiosk)")]
        public GameObject invoicePanel;
        public TMP_Text invoiceHeaderText;
        public TMP_Text invoiceDetailsText;
        public TMP_Text invoiceTotalPaidText;

        [Header("8. Màn hình Chiến Thắng & Điểm Số (Victory Screen)")]
        public GameObject victoryPanel;
        public TMP_Text victoryRankText;
        public TMP_Text victoryScoreDetailsText;

        [Header("9. Menu Tạm Dừng Nổi Trong VR (Pause Menu)")]
        public GameObject pauseMenuCanvasRoot;
        public TMP_Text pauseLocomotionLabel;

        [Header("Thông báo nhanh (Toast Notification)")]
        public GameObject toastBannerObject;
        public TMP_Text toastBannerText;

        private float toastHideTimer;
        private readonly List<GameObject> spawnedCartRowObjects = new List<GameObject>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
        }

        private void Start()
        {
            if (ShoppingCart.Instance != null)
            {
                ShoppingCart.Instance.OnCartChanged += RefreshCartAndCheckoutUI;
            }

            if (MissionManager.Instance != null)
            {
                MissionManager.Instance.OnMissionProgressUpdated += RefreshShoppingListUI;
            }

            RefreshShoppingListUI();
            RefreshCartAndCheckoutUI();
            RefreshLocomotionLabels();

            if (toastBannerObject != null)
            {
                toastBannerObject.SetActive(false);
            }

            if (pauseMenuCanvasRoot != null)
            {
                pauseMenuCanvasRoot.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (ShoppingCart.Instance != null)
            {
                ShoppingCart.Instance.OnCartChanged -= RefreshCartAndCheckoutUI;
            }

            if (MissionManager.Instance != null)
            {
                MissionManager.Instance.OnMissionProgressUpdated -= RefreshShoppingListUI;
            }
        }

        private void Update()
        {
            if (toastHideTimer > 0f)
            {
                toastHideTimer -= Time.unscaledDeltaTime;
                if (toastHideTimer <= 0f && toastBannerObject != null)
                {
                    toastBannerObject.SetActive(false);
                }
            }
        }

        /// <summary>
        /// Đồng bộ hiển thị của 9 màn hình theo trạng thái hiện tại của GameManager.
        /// Trong không gian 3D VR, các bảng tại quầy kệ (Cart, Checkout) luôn trực quan tại đúng khu vực,
        /// còn Kiosk cửa vào chuyển đổi giữa MainMenu / StartGame / Instructions / Victory.
        /// </summary>
        public void ApplyGameStateUI(GameState state)
        {
            if (mainMenuPanel != null)
                mainMenuPanel.SetActive(state == GameState.MainMenu || state == GameState.Playing || state == GameState.Checkout);

            if (startGamePanel != null)
                startGamePanel.SetActive(state == GameState.StartGame);

            if (instructionsPanel != null)
                instructionsPanel.SetActive(state == GameState.Instructions);

            // Shopping List và Shopping Cart luôn hiển thị trực quan khi người chơi đi mua sắm
            if (shoppingListPanel != null)
                shoppingListPanel.SetActive(true);

            if (shoppingCartPanel != null)
                shoppingCartPanel.SetActive(true);

            if (checkoutPanel != null)
                checkoutPanel.SetActive(true);

            if (invoicePanel != null)
                invoicePanel.SetActive(state == GameState.Invoice || state == GameState.Victory ||
                                       (GameManager.Instance != null && GameManager.Instance.LatestInvoice != null));

            if (victoryPanel != null)
                victoryPanel.SetActive(state == GameState.Victory);

            if (pauseMenuCanvasRoot != null && state != GameState.Paused)
                pauseMenuCanvasRoot.SetActive(false);

            RefreshShoppingListUI();
            RefreshCartAndCheckoutUI();
            RefreshLocomotionLabels();
        }

        public void ToggleShoppingListPanel()
        {
            if (shoppingListPanel != null)
            {
                shoppingListPanel.SetActive(!shoppingListPanel.activeSelf);
                if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClick();
            }
        }

        public void ShowPauseMenuInFrontOfPlayer(bool visible)
        {
            if (pauseMenuCanvasRoot == null)
            {
                return;
            }

            pauseMenuCanvasRoot.SetActive(visible);
            if (visible && Camera.main != null)
            {
                Transform cam = Camera.main.transform;
                Vector3 forwardFlat = new Vector3(cam.forward.x, 0f, cam.forward.z).normalized;
                if (forwardFlat.sqrMagnitude < 0.01f) forwardFlat = Vector3.forward;

                Vector3 targetPos = cam.position + forwardFlat * 1.45f;
                targetPos.y = Mathf.Max(1.35f, cam.position.y - 0.08f);
                pauseMenuCanvasRoot.transform.SetPositionAndRotation(
                    targetPos,
                    Quaternion.LookRotation(forwardFlat, Vector3.up));
            }

            RefreshLocomotionLabels();
        }

        public void UpdateLiveTimer(float seconds)
        {
            if (shoppingListTimerText != null)
            {
                int mins = Mathf.FloorToInt(seconds / 60f);
                int secs = Mathf.FloorToInt(seconds % 60f);
                int totalScore = GameManager.Instance != null ? GameManager.Instance.CurrentScore : 0;
                shoppingListTimerText.text = $"Thời gian: {mins:00}:{secs:00}  |  Điểm tích lũy: {totalScore}";
            }
        }

        /// <summary>
        /// Cập nhật nội dung bảng Danh sách mua sắm (Shopping List) và bản xem trước trên màn hình Start Game.
        /// </summary>
        public void RefreshShoppingListUI()
        {
            if (MissionManager.Instance == null)
            {
                return;
            }

            IReadOnlyList<MissionObjective> list = MissionManager.Instance.CurrentObjectives;
            StringBuilder sb = new StringBuilder();

            if (list.Count == 0)
            {
                sb.AppendLine("<i>Chưa có nhiệm vụ. Bấm 'BẮT ĐẦU MUA SẮM' để nhận đơn hàng!</i>");
            }
            else
            {
                for (int i = 0; i < list.Count; i++)
                {
                    MissionObjective obj = list[i];
                    if (obj.targetProduct == null) continue;

                    string statusIcon = obj.IsCompleted
                        ? "<color=#4ADE80>[ĐỦ]</color>"
                        : "<color=#FACC15>[CẦN]</color>";

                    string areaTag = obj.targetProduct.GetCategoryDisplayName();
                    sb.AppendLine($"{statusIcon} <b>{obj.targetProduct.productName}</b>: {obj.currentQuantity}/{obj.requiredQuantity} {obj.targetProduct.unitName} <size=80%><color=#94A3B8>({areaTag})</color></size>");
                }

                if (MissionManager.Instance.AreAllObjectivesCompleted)
                {
                    sb.AppendLine("\n<color=#4ADE80><b>>> ĐÃ ĐỦ HÀNG! Hãy đến QUẦY THANH TOÁN!</b></color>");
                }
            }

            string builtText = sb.ToString();
            if (shoppingListContentText != null)
            {
                shoppingListContentText.text = builtText;
            }

            if (startGameMissionPreviewText != null)
            {
                startGameMissionPreviewText.text = "<b>ĐƠN HÀNG MỤC TIÊU HIỆN TẠI:</b>\n" + builtText;
            }
        }

        /// <summary>
        /// Cập nhật đồng thời màn hình Giỏ hàng (kèm nút Xóa từng sản phẩm) và màn hình Quầy thanh toán.
        /// </summary>
        public void RefreshCartAndCheckoutUI()
        {
            RefreshShoppingCartScreen();
            RefreshCheckoutScreen();
        }

        public void RefreshShoppingCartScreen()
        {
            // Xóa các dòng UI cũ
            for (int i = 0; i < spawnedCartRowObjects.Count; i++)
            {
                if (spawnedCartRowObjects[i] != null)
                {
                    Destroy(spawnedCartRowObjects[i]);
                }
            }
            spawnedCartRowObjects.Clear();

            if (ShoppingCart.Instance == null)
            {
                return;
            }

            IReadOnlyList<CartItem> items = ShoppingCart.Instance.Items;
            if (cartEmptyHintText != null)
            {
                cartEmptyHintText.gameObject.SetActive(items.Count == 0);
            }

            if (cartRowsContainer != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    CartItem item = items[i];
                    if (item == null || item.productData == null) continue;
                    CreateInteractiveCartRow(item);
                }
            }

            if (cartTotalSummaryText != null)
            {
                cartTotalSummaryText.text =
                    $"Số lượng: <b>{ShoppingCart.Instance.TotalItemCount}</b> món   |   " +
                    $"Tổng cộng: <color=#FDE047><b>{ShoppingCart.Instance.GetFormattedTotalAmount()}</b></color>";
            }
        }

        /// <summary>
        /// Sinh động từng dòng sản phẩm trên màn hình Giỏ hàng kèm nút [Xóa] tương tác trực tiếp bằng tia VR.
        /// </summary>
        private void CreateInteractiveCartRow(CartItem item)
        {
            GameObject rowObj = new GameObject("CartRow_" + item.ProductId, typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
            rowObj.transform.SetParent(cartRowsContainer, false);

            RectTransform rowRect = rowObj.GetComponent<RectTransform>();
            rowRect.sizeDelta = new Vector2(520f, 44f);

            Image rowBg = rowObj.GetComponent<Image>();
            rowBg.color = new Color(0.14f, 0.21f, 0.32f, 0.92f);

            HorizontalLayoutGroup layout = rowObj.GetComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(10, 10, 4, 4);
            layout.spacing = 8f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = false;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;

            // Nhãn thông tin mặt hàng + SL + Thành tiền
            GameObject labelObj = new GameObject("ItemInfo", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelObj.transform.SetParent(rowObj.transform, false);
            RectTransform labelRect = labelObj.GetComponent<RectTransform>();
            labelRect.sizeDelta = new Vector2(415f, 36f);

            TextMeshProUGUI tmp = labelObj.GetComponent<TextMeshProUGUI>();
            if (vietnameseFont != null) tmp.font = vietnameseFont;
            tmp.fontSize = 18f;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.enableWordWrapping = false;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.text = $"<b>{item.ProductName}</b>  x{item.quantity}  <color=#93C5FD>({item.GetFormattedSubTotal()})</color>";

            // Nút [Xóa] 1 sản phẩm khỏi giỏ
            GameObject btnObj = new GameObject("DeleteBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(rowObj.transform, false);
            RectTransform btnRect = btnObj.GetComponent<RectTransform>();
            btnRect.sizeDelta = new Vector2(78f, 34f);

            Image btnImg = btnObj.GetComponent<Image>();
            btnImg.color = new Color(0.82f, 0.22f, 0.26f, 1f);

            Button btn = btnObj.GetComponent<Button>();
            string capturedProductId = item.ProductId;
            btn.onClick.AddListener(() =>
            {
                if (ShoppingCart.Instance != null)
                {
                    ShoppingCart.Instance.RemoveOneProductById(capturedProductId);
                }
            });

            GameObject btnTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            btnTextObj.transform.SetParent(btnObj.transform, false);
            RectTransform btRect = btnTextObj.GetComponent<RectTransform>();
            btRect.anchorMin = Vector2.zero;
            btRect.anchorMax = Vector2.one;
            btRect.offsetMin = Vector2.zero;
            btRect.offsetMax = Vector2.zero;

            TextMeshProUGUI btnTmp = btnTextObj.GetComponent<TextMeshProUGUI>();
            if (vietnameseFont != null) btnTmp.font = vietnameseFont;
            btnTmp.text = "Xóa";
            btnTmp.fontSize = 17f;
            btnTmp.fontStyle = FontStyles.Bold;
            btnTmp.color = Color.white;
            btnTmp.alignment = TextAlignmentOptions.Center;

            spawnedCartRowObjects.Add(rowObj);
        }

        /// <summary>
        /// Cập nhật bảng tính tiền chi tiết tại màn hình POS Quầy Thanh Toán.
        /// </summary>
        public void RefreshCheckoutScreen()
        {
            if (ShoppingCart.Instance == null)
            {
                return;
            }

            IReadOnlyList<CartItem> items = ShoppingCart.Instance.Items;
            if (checkoutItemsTableText != null)
            {
                if (items.Count == 0)
                {
                    checkoutItemsTableText.text =
                        "<color=#94A3B8><i>Chưa có sản phẩm trong giỏ hàng.\nHãy đặt sản phẩm vào giỏ và mang tới quầy thu ngân để thanh toán!</i></color>";
                }
                else
                {
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine("<b>MÃ    | SẢN PHẨM                | SL | ĐƠN GIÁ     | THÀNH TIỀN</b>");
                    sb.AppendLine("------------------------------------------------------------------");
                    for (int i = 0; i < items.Count; i++)
                    {
                        CartItem ci = items[i];
                        if (ci == null || ci.productData == null) continue;

                        string unitStr = ci.productData.GetFormattedPrice();
                        string subStr = ci.GetFormattedSubTotal();
                        sb.AppendLine($"{ci.ProductId,-5} | {TruncateText(ci.ProductName, 22),-22} | {ci.quantity,2} | {unitStr,11} | <color=#FDE047>{subStr,11}</color>");
                    }
                    checkoutItemsTableText.text = sb.ToString();
                }
            }

            if (checkoutTotalBillText != null)
            {
                checkoutTotalBillText.text =
                    $"TỔNG SỐ LƯỢNG: <b>{ShoppingCart.Instance.TotalItemCount}</b> sản phẩm\n" +
                    $"TỔNG HÓA ĐƠN: <size=125%><color=#4ADE80><b>{ShoppingCart.Instance.GetFormattedTotalAmount()}</b></color></size>";
            }
        }

        public void ShowCheckoutStatusMessage(string msg, bool isError)
        {
            if (checkoutStatusBannerText != null)
            {
                checkoutStatusBannerText.color = isError
                    ? new Color(1f, 0.45f, 0.45f)
                    : new Color(0.35f, 0.98f, 0.62f);
                checkoutStatusBannerText.text = msg;
            }
        }

        /// <summary>
        /// Đổ dữ liệu chi tiết lên màn hình Hóa Đơn (Invoice) tại Khu vực xuất hóa đơn.
        /// </summary>
        public void PopulateInvoiceScreen(InvoiceRecord invoice)
        {
            if (invoice == null)
            {
                return;
            }

            if (invoiceHeaderText != null)
            {
                invoiceHeaderText.text =
                    $"<b>HÓA ĐƠN BÁN LẺ - VR SUPERMARKET</b>\n" +
                    $"Mã HĐ: <b>{invoice.invoiceCode}</b>   |   Ngày giờ: {invoice.timestampText}";
            }

            if (invoiceDetailsText != null)
            {
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < invoice.lines.Count; i++)
                {
                    InvoiceLineRecord line = invoice.lines[i];
                    string uPrice = string.Format("{0:N0}đ", line.unitPrice).Replace(",", ".");
                    string sTotal = string.Format("{0:N0}đ", line.subTotal).Replace(",", ".");
                    sb.AppendLine($"{i + 1}. <b>{line.productName}</b> ({line.productId}) — {line.quantity} x {uPrice} = <b>{sTotal}</b>");
                }
                invoiceDetailsText.text = sb.ToString();
            }

            if (invoiceTotalPaidText != null)
            {
                string totalStr = string.Format("{0:N0} đ", invoice.totalAmount).Replace(",", ".");
                invoiceTotalPaidText.text =
                    $"Tổng mặt hàng: <b>{invoice.totalUnits}</b>   |   ĐÃ THANH TOÁN: <color=#16A34A><b>{totalStr}</b></color>";
            }
        }

        /// <summary>
        /// Hiển thị kết quả điểm thưởng và đánh giá trên màn hình Victory Screen.
        /// </summary>
        public void PopulateVictoryScreen(InvoiceRecord invoice, MissionEvaluationResult eval, int cumulativeScore)
        {
            if (eval == null)
            {
                return;
            }

            if (victoryRankText != null)
            {
                victoryRankText.text = $"<color=#FDE047>{eval.rankTitle}</color>";
            }

            if (victoryScoreDetailsText != null)
            {
                int mins = Mathf.FloorToInt(eval.completionTimeSeconds / 60f);
                int secs = Mathf.FloorToInt(eval.completionTimeSeconds % 60f);
                string billStr = invoice != null
                    ? string.Format("{0:N0} đ", invoice.totalAmount).Replace(",", ".")
                    : "0 đ";

                victoryScoreDetailsText.text =
                    $"• Mục tiêu hoàn thành: <b>{eval.completedObjectivesCount}/{eval.totalObjectivesCount}</b> loại mặt hàng\n" +
                    $"• Số lượng đúng yêu cầu: <b>{eval.correctUnitsCollected}/{eval.totalRequiredUnits}</b> món (Dư ngoài DS: {eval.extraUnrequestedUnits})\n" +
                    $"• Thời gian hoàn thành: <b>{mins:00}:{secs:00}</b>   |   Tổng hóa đơn: <b>{billStr}</b>\n" +
                    $"• Điểm cơ bản: +{eval.baseScore}  |  Thưởng chính xác: +{eval.accuracyBonus}  |  Thưởng tốc độ: +{eval.speedBonus}\n" +
                    $"• <b>ĐIỂM ĐƠN HÀNG NÀY: <color=#4ADE80>{eval.finalScore} ĐIỂM</color></b> (Tổng tích lũy: {cumulativeScore})\n\n" +
                    $"<i>\"{eval.summaryComment}\"</i>";
            }
        }

        /// <summary>
        /// Cập nhật nhãn trạng thái chế độ Di chuyển & Xoay trên Main Menu và Pause Menu.
        /// </summary>
        public void RefreshLocomotionLabels()
        {
            if (PlayerVRController.Instance == null)
            {
                return;
            }

            string moveStr = PlayerVRController.Instance.useContinuousMove ? "Continuous Move (Mượt)" : "Teleportation (Dịch chuyển)";
            string turnStr = PlayerVRController.Instance.useSmoothTurn ? "Smooth Turn (Xoay mượt)" : "Snap Turn (Xoay góc 45°)";
            string combined = $"Di chuyển: <b>{moveStr}</b>\nXoay góc nhìn: <b>{turnStr}</b>";

            if (locomotionStatusText != null)
            {
                locomotionStatusText.text = combined;
            }

            if (pauseLocomotionLabel != null)
            {
                pauseLocomotionLabel.text = combined;
            }
        }

        public void OnClickToggleMoveMode()
        {
            if (PlayerVRController.Instance != null)
            {
                PlayerVRController.Instance.ToggleMoveMode();
                if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClick();
                RefreshLocomotionLabels();
            }
        }

        public void OnClickToggleTurnMode()
        {
            if (PlayerVRController.Instance != null)
            {
                PlayerVRController.Instance.ToggleTurnMode();
                if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClick();
                RefreshLocomotionLabels();
            }
        }

        public void ShowToastNotification(string message, float durationSeconds = 4f)
        {
            if (toastBannerObject == null || toastBannerText == null)
            {
                return;
            }

            toastBannerText.text = message;
            toastBannerObject.SetActive(true);
            toastHideTimer = Mathf.Max(1.5f, durationSeconds);
        }

        private static string TruncateText(string value, int maxChars)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= maxChars)
            {
                return value ?? string.Empty;
            }
            return value.Substring(0, maxChars - 1) + "…";
        }
    }
}
