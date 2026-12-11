using System;
using System.Collections.Generic;
using UnityEngine;

namespace VRSupermarket
{
    /// <summary>
    /// Một mục tiêu mặt hàng cụ thể trong Danh sách mua sắm (Shopping List).
    /// </summary>
    [Serializable]
    public class MissionObjective
    {
        public ProductData targetProduct;
        public int requiredQuantity = 1;
        public int currentQuantity;

        public bool IsCompleted => currentQuantity >= requiredQuantity;
    }

    /// <summary>
    /// Kết quả chấm điểm và đánh giá đơn hàng khi người chơi hoàn tất thanh toán.
    /// </summary>
    [Serializable]
    public class MissionEvaluationResult
    {
        public int completedObjectivesCount;
        public int totalObjectivesCount;
        public int correctUnitsCollected;
        public int totalRequiredUnits;
        public int extraUnrequestedUnits;
        public int baseScore;
        public int accuracyBonus;
        public int speedBonus;
        public int penaltyPoints;
        public int finalScore;
        public float completionTimeSeconds;
        public string rankTitle;
        public string summaryComment;
    }

    /// <summary>
    /// Quản lý hệ thống Nhiệm vụ Mua sắm (Shopping List) và Chấm điểm thưởng:
    /// - Phát sinh danh sách mua sắm đa dạng theo từng lượt chơi.
    /// - Theo dõi tiến độ thời gian thực khi người chơi bỏ sản phẩm vào giỏ.
    /// - Kích hoạt hiệu ứng và âm thanh thông báo khi lấy đủ danh sách hàng.
    /// - Đánh giá độ chính xác, tốc độ và xếp hạng S / A / B / C khi thanh toán xong.
    /// </summary>
    public class MissionManager : MonoBehaviour
    {
        public static MissionManager Instance { get; private set; }

        [Header("Cấu hình nhiệm vụ")]
        [Tooltip("Số lượng loại mặt hàng cần tìm trong mỗi đơn hàng nhiệm vụ")]
        [Range(3, 8)]
        public int defaultMissionItemTypes = 5;

        [Tooltip("Thời gian chuẩn (giây) để nhận điểm thưởng tốc độ tối đa")]
        public float targetCompletionSeconds = 180f;

        [Header("Hiệu ứng hoàn thành nhiệm vụ")]
        public ParticleSystem missionCompleteVFX;

        [SerializeField]
        private List<MissionObjective> currentObjectives = new List<MissionObjective>();

        private bool hasAnnouncedAllCollected;

        public event Action OnMissionProgressUpdated;
        public event Action OnAllMissionItemsCollected;

        public IReadOnlyList<MissionObjective> CurrentObjectives => currentObjectives;

        /// <summary>
        /// Kiểm tra người chơi đã lấy đủ toàn bộ sản phẩm yêu cầu vào giỏ chưa.
        /// </summary>
        public bool AreAllObjectivesCompleted
        {
            get
            {
                if (currentObjectives.Count == 0)
                {
                    return false;
                }

                for (int i = 0; i < currentObjectives.Count; i++)
                {
                    if (!currentObjectives[i].IsCompleted)
                    {
                        return false;
                    }
                }
                return true;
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
        }

        private void Start()
        {
            if (ShoppingCart.Instance != null)
            {
                ShoppingCart.Instance.OnCartChanged += RefreshProgressFromCart;
            }
        }

        private void OnDestroy()
        {
            if (ShoppingCart.Instance != null)
            {
                ShoppingCart.Instance.OnCartChanged -= RefreshProgressFromCart;
            }
        }

        /// <summary>
        /// Khởi tạo danh sách mua sắm mới đảm bảo rải đều nhiều khu vực kệ hàng và không vượt quá tồn kho trên kệ.
        /// </summary>
        public void GenerateNewMission(int desiredTypeCount = -1)
        {
            currentObjectives.Clear();
            hasAnnouncedAllCollected = false;

            if (ShoppingManager.Instance == null || ShoppingManager.Instance.AllProducts.Count == 0)
            {
                OnMissionProgressUpdated?.Invoke();
                return;
            }

            ShoppingManager.Instance.RefreshSceneProductList();

            int countToPick = desiredTypeCount > 0 ? desiredTypeCount : defaultMissionItemTypes;
            List<ProductData> candidates = new List<ProductData>();

            for (int i = 0; i < ShoppingManager.Instance.AllProducts.Count; i++)
            {
                ProductData p = ShoppingManager.Instance.AllProducts[i];
                if (p != null && ShoppingManager.Instance.CountAvailableStockInScene(p.productId) > 0)
                {
                    candidates.Add(p);
                }
            }

            // Trộn ngẫu nhiên danh sách ứng viên (Fisher-Yates Shuffle)
            for (int i = candidates.Count - 1; i > 0; i--)
            {
                int swapIdx = UnityEngine.Random.Range(0, i + 1);
                ProductData temp = candidates[i];
                candidates[i] = candidates[swapIdx];
                candidates[swapIdx] = temp;
            }

            int finalCount = Mathf.Min(countToPick, candidates.Count);
            for (int i = 0; i < finalCount; i++)
            {
                ProductData chosen = candidates[i];
                int availableOnShelf = ShoppingManager.Instance.CountAvailableStockInScene(chosen.productId);
                int maxReq = Mathf.Min(2, availableOnShelf);
                int reqQty = maxReq >= 2 && (i % 2 == 0) ? 2 : 1;

                currentObjectives.Add(new MissionObjective
                {
                    targetProduct = chosen,
                    requiredQuantity = Mathf.Max(1, reqQty),
                    currentQuantity = 0
                });
            }

            RefreshProgressFromCart();
        }

        /// <summary>
        /// Đồng bộ số lượng hàng đã nhặt trong Giỏ hàng với Danh sách nhiệm vụ.
        /// </summary>
        public void RefreshProgressFromCart()
        {
            for (int i = 0; i < currentObjectives.Count; i++)
            {
                MissionObjective obj = currentObjectives[i];
                if (obj.targetProduct != null && ShoppingCart.Instance != null)
                {
                    obj.currentQuantity = ShoppingCart.Instance.GetQuantityOfProduct(obj.targetProduct.productId);
                }
                else
                {
                    obj.currentQuantity = 0;
                }
            }

            OnMissionProgressUpdated?.Invoke();

            bool allDone = AreAllObjectivesCompleted;
            if (allDone && !hasAnnouncedAllCollected)
            {
                hasAnnouncedAllCollected = true;
                TriggerMissionCollectedCelebration();
                OnAllMissionItemsCollected?.Invoke();
            }
            else if (!allDone)
            {
                hasAnnouncedAllCollected = false;
            }
        }

        private void TriggerMissionCollectedCelebration()
        {
            if (SoundManager.Instance != null)
            {
                SoundManager.Instance.PlayMissionComplete();
            }

            if (missionCompleteVFX != null)
            {
                if (Camera.main != null)
                {
                    Transform cam = Camera.main.transform;
                    missionCompleteVFX.transform.position = cam.position + cam.forward * 1.4f + Vector3.up * 0.4f;
                }
                missionCompleteVFX.Play();
            }

            if (UIManager.Instance != null)
            {
                UIManager.Instance.ShowToastNotification(
                    "TUYỆT VỜI! Bạn đã lấy đủ danh sách mua sắm!\nHãy mang giỏ hàng đến QUẦY THANH TOÁN.", 5.0f);
            }
        }

        /// <summary>
        /// Chấm điểm chi tiết đơn hàng khi người chơi hoàn tất thanh toán tại quầy thu ngân.
        /// </summary>
        public MissionEvaluationResult EvaluateCompletedOrder(IReadOnlyList<CartItem> purchasedItems, float elapsedSeconds)
        {
            MissionEvaluationResult result = new MissionEvaluationResult
            {
                totalObjectivesCount = currentObjectives.Count,
                completionTimeSeconds = Mathf.Max(1f, elapsedSeconds)
            };

            Dictionary<string, int> boughtMap = new Dictionary<string, int>();
            int totalBoughtUnits = 0;

            if (purchasedItems != null)
            {
                for (int i = 0; i < purchasedItems.Count; i++)
                {
                    CartItem item = purchasedItems[i];
                    if (item != null && !string.IsNullOrEmpty(item.ProductId))
                    {
                        boughtMap[item.ProductId] = item.quantity;
                        totalBoughtUnits += item.quantity;
                    }
                }
            }

            int matchedRequiredUnits = 0;
            for (int i = 0; i < currentObjectives.Count; i++)
            {
                MissionObjective obj = currentObjectives[i];
                if (obj.targetProduct == null) continue;

                result.totalRequiredUnits += obj.requiredQuantity;
                boughtMap.TryGetValue(obj.targetProduct.productId, out int boughtQty);

                int validUnits = Mathf.Min(boughtQty, obj.requiredQuantity);
                matchedRequiredUnits += validUnits;

                if (boughtQty >= obj.requiredQuantity)
                {
                    result.completedObjectivesCount++;
                }
            }

            result.correctUnitsCollected = matchedRequiredUnits;
            result.extraUnrequestedUnits = Mathf.Max(0, totalBoughtUnits - matchedRequiredUnits);

            // Tính điểm thưởng:
            // - Mỗi sản phẩm lấy đúng yêu cầu: +200 điểm
            // - Thưởng hoàn thành trọn vẹn 100% danh sách: +400 điểm
            // - Thưởng mua chính xác không dư thừa mặt hàng ngoài danh sách: +200 điểm
            // - Thưởng tốc độ hoàn thành sớm: tối đa +300 điểm
            // - Trừ nhẹ nếu lấy nhầm/thừa quá nhiều: -30 điểm / món dư
            result.baseScore = matchedRequiredUnits * 200;

            bool fullListDone = result.totalObjectivesCount > 0 &&
                                result.completedObjectivesCount == result.totalObjectivesCount;

            if (fullListDone)
            {
                result.accuracyBonus += 400;
                if (result.extraUnrequestedUnits == 0)
                {
                    result.accuracyBonus += 200;
                }
            }

            if (fullListDone && elapsedSeconds < targetCompletionSeconds)
            {
                float ratio = 1f - (elapsedSeconds / targetCompletionSeconds);
                result.speedBonus = Mathf.RoundToInt(ratio * 300f);
            }

            result.penaltyPoints = result.extraUnrequestedUnits * 30;
            result.finalScore = Mathf.Max(50, result.baseScore + result.accuracyBonus + result.speedBonus - result.penaltyPoints);

            // Xếp hạng và nhận xét tiếng Việt
            float completionRate = result.totalRequiredUnits > 0
                ? (float)result.correctUnitsCollected / result.totalRequiredUnits
                : 1f;

            if (fullListDone && result.extraUnrequestedUnits == 0 && result.speedBonus >= 100)
            {
                result.rankTitle = "HẠNG S - XUẤT SẮC";
                result.summaryComment = "Hoàn hảo! Bạn tìm đúng 100% mặt hàng, đúng số lượng và thanh toán cực kỳ nhanh chóng!";
            }
            else if (fullListDone)
            {
                result.rankTitle = "HẠNG A - RẤT TỐT";
                result.summaryComment = "Tuyệt vời! Bạn đã hoàn thành đầy đủ danh sách mua sắm được giao.";
            }
            else if (completionRate >= 0.6f)
            {
                result.rankTitle = "HẠNG B - KHÁ";
                result.summaryComment = "Khá tốt! Bạn đã mua được phần lớn danh sách, hãy kiểm tra kỹ số lượng ở lượt sau nhé.";
            }
            else
            {
                result.rankTitle = "HẠNG C - HOÀN THÀNH";
                result.summaryComment = "Đơn hàng đã thanh toán thành công, nhưng vẫn còn thiếu nhiều sản phẩm trong nhiệm vụ.";
            }

            return result;
        }
    }
}
