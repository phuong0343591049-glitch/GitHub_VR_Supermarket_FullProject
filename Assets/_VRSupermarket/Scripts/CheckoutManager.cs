using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace VRSupermarket
{
    /// <summary>
    /// Một dòng chi tiết lưu cứng trên Hóa đơn thanh toán (Invoice).
    /// </summary>
    [Serializable]
    public class InvoiceLineRecord
    {
        public string productId;
        public string productName;
        public int quantity;
        public float unitPrice;
        public float subTotal;
    }

    /// <summary>
    /// Hồ sơ Hóa đơn xuất ra sau khi thanh toán thành công tại quầy thu ngân.
    /// </summary>
    [Serializable]
    public class InvoiceRecord
    {
        public string invoiceCode;
        public string timestampText;
        public List<InvoiceLineRecord> lines = new List<InvoiceLineRecord>();
        public int totalUnits;
        public float totalAmount;
    }

    /// <summary>
    /// Quản lý Quầy Thanh Toán (Checkout Counter) và Khu Vực Xuất Hóa Đơn (Invoice Station):
    /// - Nhận diện khi người chơi hoặc giỏ hàng tiến vào quầy thu ngân.
    /// - Mô phỏng quét mã vạch kèm tia laser và tiếng bíp thu ngân.
    /// - Hiển thị đầy đủ danh sách sản phẩm, số lượng, đơn giá, thành tiền, tổng hóa đơn.
    /// - Xử lý nút Xác nhận thanh toán, thông báo thành công và in phiếu hóa đơn 3D tại quầy xuất hóa đơn.
    /// </summary>
    public class CheckoutManager : MonoBehaviour
    {
        public static CheckoutManager Instance { get; private set; }

        [Header("Hiệu ứng máy quét mã vạch & Xuất phiếu in 3D")]
        [SerializeField] private Light scannerLaserLight;
        [SerializeField] private Renderer scannerIndicatorRenderer;
        [SerializeField] private GameObject printedReceipt3DObject;
        [SerializeField] private TMP_Text printedReceipt3DText;

        private bool isScanningInProgress;
        private InvoiceRecord lastInvoice;

        public InvoiceRecord LastInvoice => lastInvoice;
        public bool IsScanning => isScanningInProgress;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;

            if (printedReceipt3DObject != null)
            {
                printedReceipt3DObject.SetActive(false);
            }
        }

        private void Start()
        {
            if (ShoppingCart.Instance != null)
            {
                ShoppingCart.Instance.OnCartChanged += OnCartUpdated;
            }
        }

        private void OnDestroy()
        {
            if (ShoppingCart.Instance != null)
            {
                ShoppingCart.Instance.OnCartChanged -= OnCartUpdated;
            }
        }

        public void ConfigureCheckoutVisuals(
            Light laserLight,
            Renderer indicatorRenderer,
            GameObject receipt3DObj,
            TMP_Text receipt3DLabel)
        {
            scannerLaserLight = laserLight;
            scannerIndicatorRenderer = indicatorRenderer;
            printedReceipt3DObject = receipt3DObj;
            printedReceipt3DText = receipt3DLabel;

            if (printedReceipt3DObject != null)
            {
                printedReceipt3DObject.SetActive(false);
            }
        }

        private void OnCartUpdated()
        {
            if (UIManager.Instance != null)
            {
                UIManager.Instance.RefreshCheckoutScreen();
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other == null)
            {
                return;
            }

            bool isPlayerOrCart =
                other.GetComponentInParent<PlayerVRController>() != null ||
                other.GetComponentInParent<ShoppingCart>() != null ||
                (Camera.main != null && other.transform.IsChildOf(Camera.main.transform.root));

            if (isPlayerOrCart && GameManager.Instance != null)
            {
                GameManager.Instance.NotifyPlayerEnteredCheckoutZone();
            }
        }

        /// <summary>
        /// Thực hiện hiệu ứng quét mã vạch từng món hàng trong giỏ với âm thanh "Bíp" thu ngân thực tế.
        /// </summary>
        public void TriggerBarcodeScanPreview()
        {
            if (isScanningInProgress)
            {
                return;
            }

            if (ShoppingCart.Instance == null || ShoppingCart.Instance.Items.Count == 0)
            {
                if (UIManager.Instance != null)
                {
                    UIManager.Instance.ShowCheckoutStatusMessage(
                        "Giỏ hàng đang trống! Hãy chọn sản phẩm trên kệ trước khi quét mã.", isError: true);
                }
                return;
            }

            StartCoroutine(ScanItemsRoutine(confirmAfterScan: false));
        }

        /// <summary>
        /// Nút "XÁC NHẬN THANH TOÁN" trên màn hình Quầy Thu Ngân.
        /// </summary>
        public void ConfirmCheckoutPayment()
        {
            if (isScanningInProgress)
            {
                return;
            }

            if (ShoppingCart.Instance == null || ShoppingCart.Instance.Items.Count == 0)
            {
                if (UIManager.Instance != null)
                {
                    UIManager.Instance.ShowCheckoutStatusMessage(
                        "Không thể thanh toán: Giỏ hàng của bạn chưa có sản phẩm nào!", isError: true);
                }
                return;
            }

            StartCoroutine(ScanItemsRoutine(confirmAfterScan: true));
        }

        private IEnumerator ScanItemsRoutine(bool confirmAfterScan)
        {
            isScanningInProgress = true;

            IReadOnlyList<CartItem> items = ShoppingCart.Instance.Items;
            int count = items.Count;

            for (int i = 0; i < count; i++)
            {
                CartItem item = items[i];
                if (item == null) continue;

                if (SoundManager.Instance != null)
                {
                    SoundManager.Instance.PlayBarcodeScan(transform.position);
                }

                SetScannerFlash(true);
                if (UIManager.Instance != null)
                {
                    UIManager.Instance.ShowCheckoutStatusMessage(
                        $"Đang quét mã [{item.ProductId}]: {item.ProductName} x{item.quantity}...", isError: false);
                }

                yield return new WaitForSeconds(0.14f);
                SetScannerFlash(false);
                yield return new WaitForSeconds(0.06f);
            }

            isScanningInProgress = false;

            if (!confirmAfterScan)
            {
                if (UIManager.Instance != null)
                {
                    UIManager.Instance.RefreshCheckoutScreen();
                    UIManager.Instance.ShowCheckoutStatusMessage(
                        $"Đã quét xong {ShoppingCart.Instance.TotalItemCount} sản phẩm! Bấm 'XÁC NHẬN THANH TOÁN' để hoàn tất.",
                        isError: false);
                }
                yield break;
            }

            CompletePaymentTransaction();
        }

        private void CompletePaymentTransaction()
        {
            IReadOnlyList<CartItem> cartSnapshot = ShoppingCart.Instance.Items;

            // Tạo bản ghi Hóa đơn mua hàng
            InvoiceRecord invoice = new InvoiceRecord
            {
                invoiceCode = "HD-" + DateTime.Now.ToString("HHmmss") + "-" + UnityEngine.Random.Range(10, 99),
                timestampText = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"),
                totalUnits = ShoppingCart.Instance.TotalItemCount,
                totalAmount = ShoppingCart.Instance.TotalAmount
            };

            for (int i = 0; i < cartSnapshot.Count; i++)
            {
                CartItem ci = cartSnapshot[i];
                if (ci == null) continue;

                invoice.lines.Add(new InvoiceLineRecord
                {
                    productId = ci.ProductId,
                    productName = ci.ProductName,
                    quantity = ci.quantity,
                    unitPrice = ci.UnitPrice,
                    subTotal = ci.SubTotal
                });
            }

            lastInvoice = invoice;

            // Đánh giá điểm nhiệm vụ trước khi làm sạch giỏ
            float elapsed = GameManager.Instance != null ? GameManager.Instance.ElapsedPlayTime : 60f;
            MissionEvaluationResult eval = MissionManager.Instance != null
                ? MissionManager.Instance.EvaluateCompletedOrder(cartSnapshot, elapsed)
                : new MissionEvaluationResult
                {
                    finalScore = invoice.totalUnits * 150,
                    rankTitle = "HOÀN THÀNH",
                    summaryComment = "Thanh toán đơn hàng thành công!"
                };

            // Phát âm thanh thanh toán thành công
            if (SoundManager.Instance != null)
            {
                SoundManager.Instance.PlayCheckoutSuccess();
            }

            // Xuất phiếu hóa đơn vật lý 3D tại Khu vực xuất hóa đơn
            SpawnPhysicalReceiptTicket(invoice);

            // Thu hồi các sản phẩm đã mua về kho kệ chuẩn bị cho lượt sau
            ShoppingCart.Instance.ClearCart(returnProductsToShelf: true);

            if (UIManager.Instance != null)
            {
                UIManager.Instance.ShowCheckoutStatusMessage(
                    $"THANH TOÁN THÀNH CÔNG! Mã hóa đơn: {invoice.invoiceCode}", isError: false);
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.HandleOrderPaidSuccessfully(invoice, eval);
            }
        }

        private void SpawnPhysicalReceiptTicket(InvoiceRecord invoice)
        {
            if (printedReceipt3DObject == null)
            {
                return;
            }

            printedReceipt3DObject.SetActive(true);
            if (printedReceipt3DText != null && invoice != null)
            {
                string totalFormatted = string.Format("{0:N0} đ", invoice.totalAmount).Replace(",", ".");
                printedReceipt3DText.text =
                    $"<b>VR SUPERMARKET</b>\n" +
                    $"Mã: {invoice.invoiceCode}\n" +
                    $"SL: {invoice.totalUnits} món\n" +
                    $"Tổng: <b>{totalFormatted}</b>\n" +
                    $"<i>Đã thanh toán!</i>";
            }
        }

        public void HidePhysicalReceiptTicket()
        {
            if (printedReceipt3DObject != null)
            {
                printedReceipt3DObject.SetActive(false);
            }
        }

        private void SetScannerFlash(bool active)
        {
            if (scannerLaserLight != null)
            {
                scannerLaserLight.intensity = active ? 4.0f : 1.2f;
            }

            if (scannerIndicatorRenderer != null && scannerIndicatorRenderer.material != null)
            {
                scannerIndicatorRenderer.material.color = active
                    ? new Color(0.2f, 1f, 0.4f)
                    : new Color(1f, 0.2f, 0.2f);
            }
        }
    }
}
