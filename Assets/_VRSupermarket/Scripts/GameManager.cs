using UnityEngine;

namespace VRSupermarket
{
    /// <summary>
    /// Các trạng thái vòng đời chính của trò chơi VR Supermarket.
    /// </summary>
    public enum GameState
    {
        MainMenu = 0,
        StartGame = 1,
        Instructions = 2,
        Playing = 3,
        Checkout = 4,
        Invoice = 5,
        Victory = 6,
        Paused = 7
    }

    /// <summary>
    /// Bộ điều phối trung tâm (GameManager) kết nối toàn bộ các hệ thống:
    /// PlayerVRController, ShoppingManager, ShoppingCart, MissionManager, CheckoutManager, UIManager và SoundManager.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Trạng thái Game hiện tại")]
        [SerializeField] private GameState currentState = GameState.MainMenu;

        [Header("Thống kê phiên chơi")]
        [SerializeField] private float elapsedPlayTime;
        [SerializeField] private int currentScore;

        private GameState stateBeforePause = GameState.Playing;
        private InvoiceRecord latestInvoice;
        private MissionEvaluationResult latestEvaluation;

        public GameState CurrentState => currentState;
        public float ElapsedPlayTime => elapsedPlayTime;
        public int CurrentScore => currentScore;
        public InvoiceRecord LatestInvoice => latestInvoice;
        public MissionEvaluationResult LatestEvaluation => latestEvaluation;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        private void Start()
        {
            // Khởi tạo sẵn một nhiệm vụ mẫu ngay từ đầu để người chơi có thể trải nghiệm ngay lập tức
            // hoặc bấm Start Game từ Main Menu Kiosk trước cửa siêu thị
            if (MissionManager.Instance != null)
            {
                MissionManager.Instance.GenerateNewMission(5);
            }

            EnterMainMenuState();
        }

        private void Update()
        {
            if (currentState == GameState.Playing || currentState == GameState.Checkout)
            {
                elapsedPlayTime += Time.deltaTime;
                if (UIManager.Instance != null)
                {
                    UIManager.Instance.UpdateLiveTimer(elapsedPlayTime);
                }
            }
        }

        /// <summary>
        /// Mở màn hình Main Menu tại sảnh đón khách cửa siêu thị.
        /// </summary>
        public void EnterMainMenuState()
        {
            Time.timeScale = 1f;
            currentState = GameState.MainMenu;

            if (SoundManager.Instance != null)
            {
                SoundManager.Instance.PlaySupermarketBGM();
            }

            if (UIManager.Instance != null)
            {
                UIManager.Instance.ApplyGameStateUI(currentState);
            }
        }

        /// <summary>
        /// Chuyển từ Main Menu sang màn hình chọn chế độ Start Game (nhận danh sách nhiệm vụ).
        /// </summary>
        public void OpenStartGameScreen()
        {
            if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClick();
            currentState = GameState.StartGame;

            if (MissionManager.Instance != null && MissionManager.Instance.CurrentObjectives.Count == 0)
            {
                MissionManager.Instance.GenerateNewMission(5);
            }

            if (UIManager.Instance != null)
            {
                UIManager.Instance.ApplyGameStateUI(currentState);
            }
        }

        /// <summary>
        /// Mở màn hình Hướng dẫn điều khiển VR (Instructions).
        /// </summary>
        public void OpenInstructionsScreen()
        {
            if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClick();
            currentState = GameState.Instructions;

            if (UIManager.Instance != null)
            {
                UIManager.Instance.ApplyGameStateUI(currentState);
            }
        }

        /// <summary>
        /// Bắt đầu phiên mua sắm mới với số lượng mặt hàng nhiệm vụ tùy chọn (Dễ: 3 món | Chuẩn: 5 món | Khó: 7 món).
        /// </summary>
        public void StartShoppingSession(int missionItemCount = 5)
        {
            if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClick();

            Time.timeScale = 1f;
            elapsedPlayTime = 0f;
            latestInvoice = null;
            latestEvaluation = null;

            if (CheckoutManager.Instance != null)
            {
                CheckoutManager.Instance.HidePhysicalReceiptTicket();
            }

            if (ShoppingCart.Instance != null)
            {
                ShoppingCart.Instance.ClearCart(returnProductsToShelf: true);
            }

            if (ShoppingManager.Instance != null)
            {
                ShoppingManager.Instance.RestockAllShelves();
            }

            if (MissionManager.Instance != null)
            {
                MissionManager.Instance.GenerateNewMission(missionItemCount);
            }

            currentState = GameState.Playing;

            if (UIManager.Instance != null)
            {
                UIManager.Instance.ApplyGameStateUI(currentState);
                UIManager.Instance.ShowToastNotification(
                    "Bắt đầu mua sắm! Xem DANH SÁCH MUA SẮM và bỏ đúng sản phẩm vào GIỎ HÀNG.", 4.5f);
            }
        }

        /// <summary>
        /// Gọi tự động khi người chơi mang giỏ hàng đến Quầy Thanh Toán.
        /// </summary>
        public void NotifyPlayerEnteredCheckoutZone()
        {
            if (currentState == GameState.Playing || currentState == GameState.MainMenu || currentState == GameState.StartGame)
            {
                currentState = GameState.Checkout;
                if (UIManager.Instance != null)
                {
                    UIManager.Instance.ApplyGameStateUI(currentState);
                    UIManager.Instance.RefreshCheckoutScreen();
                }
            }
        }

        /// <summary>
        /// Xử lý ngay sau khi CheckoutManager xác nhận thanh toán thành công:
        /// Chuyển sang hiển thị Hóa Đơn (Invoice) tại Khu vực xuất hóa đơn và cộng điểm thưởng.
        /// </summary>
        public void HandleOrderPaidSuccessfully(InvoiceRecord invoice, MissionEvaluationResult evaluation)
        {
            latestInvoice = invoice;
            latestEvaluation = evaluation;

            if (evaluation != null)
            {
                currentScore += evaluation.finalScore;
            }

            currentState = GameState.Invoice;

            if (UIManager.Instance != null)
            {
                UIManager.Instance.PopulateInvoiceScreen(invoice);
                UIManager.Instance.PopulateVictoryScreen(invoice, evaluation, currentScore);
                UIManager.Instance.ApplyGameStateUI(currentState);
                UIManager.Instance.ShowToastNotification(
                    "Thanh toán thành công! Xem HÓA ĐƠN tại khu vực xuất hóa đơn bên cạnh quầy.", 5.0f);
            }
        }

        /// <summary>
        /// Chuyển từ màn hình Hóa đơn sang màn hình Tổng kết chiến thắng (Victory Screen).
        /// </summary>
        public void OpenVictoryScreen()
        {
            if (SoundManager.Instance != null) SoundManager.Instance.PlayMissionComplete();
            currentState = GameState.Victory;

            if (UIManager.Instance != null)
            {
                UIManager.Instance.ApplyGameStateUI(currentState);
            }
        }

        /// <summary>
        /// Bật / tắt màn hình Tạm dừng (Pause Menu) trong không gian VR.
        /// </summary>
        public void TogglePauseMenu()
        {
            if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClick();

            if (currentState == GameState.Paused)
            {
                ResumeGame();
            }
            else
            {
                stateBeforePause = currentState;
                currentState = GameState.Paused;
                if (UIManager.Instance != null)
                {
                    UIManager.Instance.ShowPauseMenuInFrontOfPlayer(true);
                }
            }
        }

        public void ResumeGame()
        {
            if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClick();
            currentState = stateBeforePause == GameState.Paused ? GameState.Playing : stateBeforePause;

            if (UIManager.Instance != null)
            {
                UIManager.Instance.ShowPauseMenuInFrontOfPlayer(false);
                UIManager.Instance.ApplyGameStateUI(currentState);
            }
        }

        /// <summary>
        /// Chơi lại lượt mua sắm mới ngay lập tức.
        /// </summary>
        public void RestartGame()
        {
            if (PlayerVRController.Instance != null)
            {
                PlayerVRController.Instance.ResetPlayerToEntrance();
            }

            StartShoppingSession(5);
        }

        /// <summary>
        /// Thoát ứng dụng (hoặc dừng Play Mode khi đang chạy trong Unity Editor).
        /// </summary>
        public void QuitGame()
        {
            if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClick();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
