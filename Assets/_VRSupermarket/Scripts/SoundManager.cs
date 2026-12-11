using UnityEngine;

namespace VRSupermarket
{
    /// <summary>
    /// Quản lý toàn bộ hệ thống âm thanh trong siêu thị thực tế ảo:
    /// - Nhạc nền siêu thị (BGM)
    /// - Âm thanh cầm sản phẩm, bỏ vào giỏ, quét mã vạch, thanh toán thành công, hoàn thành nhiệm vụ.
    /// </summary>
    public class SoundManager : MonoBehaviour
    {
        public static SoundManager Instance { get; private set; }

        [Header("Nguồn phát âm thanh (Audio Sources)")]
        [SerializeField] private AudioSource bgmSource;
        [SerializeField] private AudioSource sfxSource;

        [Header("Danh sách Audio Clips")]
        [Tooltip("Nhạc nền siêu thị nhẹ nhàng")]
        public AudioClip bgmSupermarket;

        [Tooltip("Âm thanh khi cầm / lấy sản phẩm từ kệ")]
        public AudioClip sfxGrabProduct;

        [Tooltip("Âm thanh khi bỏ sản phẩm vào giỏ hàng")]
        public AudioClip sfxAddToCart;

        [Tooltip("Âm thanh máy quét mã vạch tại quầy thu ngân")]
        public AudioClip sfxBarcodeScanner;

        [Tooltip("Âm thanh khi thanh toán hóa đơn thành công")]
        public AudioClip sfxCheckoutSuccess;

        [Tooltip("Âm thanh hiệu ứng hoàn thành nhiệm vụ mua sắm")]
        public AudioClip sfxMissionComplete;

        [Header("Thiết lập âm lượng")]
        [Range(0f, 1f)] public float bgmVolume = 0.30f;
        [Range(0f, 1f)] public float sfxVolume = 0.85f;

        private float lastGrabSoundTime = -10f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            EnsureAudioSources();
        }

        private void Start()
        {
            PlaySupermarketBGM();
        }

        /// <summary>
        /// Tự động khởi tạo AudioSource nếu chưa được gán trong Inspector để tránh lỗi NullReferenceException.
        /// </summary>
        private void EnsureAudioSources()
        {
            if (bgmSource == null)
            {
                GameObject bgmObj = new GameObject("BGM_AudioSource");
                bgmObj.transform.SetParent(transform, false);
                bgmSource = bgmObj.AddComponent<AudioSource>();
            }

            bgmSource.loop = true;
            bgmSource.playOnAwake = false;
            bgmSource.spatialBlend = 0f; // Nhạc nền 2D đều hai tai
            bgmSource.volume = bgmVolume;

            if (sfxSource == null)
            {
                GameObject sfxObj = new GameObject("SFX_AudioSource");
                sfxObj.transform.SetParent(transform, false);
                sfxSource = sfxObj.AddComponent<AudioSource>();
            }

            sfxSource.loop = false;
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;
            sfxSource.volume = sfxVolume;
        }

        /// <summary>
        /// Phát nhạc nền siêu thị xuyên suốt phiên mua sắm.
        /// </summary>
        public void PlaySupermarketBGM()
        {
            EnsureAudioSources();
            if (bgmSupermarket == null)
            {
                return;
            }

            if (bgmSource.clip != bgmSupermarket)
            {
                bgmSource.clip = bgmSupermarket;
            }

            bgmSource.volume = bgmVolume;
            if (!bgmSource.isPlaying)
            {
                bgmSource.Play();
            }
        }

        /// <summary>
        /// Âm thanh khi người chơi cầm hoặc thả sản phẩm bằng tay VR.
        /// </summary>
        public void PlayGrabProduct(Vector3? worldPos = null, float pitch = 1.0f)
        {
            if (Time.unscaledTime - lastGrabSoundTime < 0.05f)
            {
                return;
            }

            lastGrabSoundTime = Time.unscaledTime;
            PlayClip(sfxGrabProduct, worldPos, 0.75f, pitch);
        }

        /// <summary>
        /// Âm thanh khi bỏ sản phẩm vào giỏ hàng thành công.
        /// </summary>
        public void PlayAddToCart(Vector3? worldPos = null)
        {
            PlayClip(sfxAddToCart, worldPos, 0.9f, 1.0f);
        }

        /// <summary>
        /// Âm thanh nhẹ khi lấy sản phẩm ra khỏi giỏ hàng.
        /// </summary>
        public void PlayRemoveFromCart(Vector3? worldPos = null)
        {
            PlayClip(sfxGrabProduct, worldPos, 0.65f, 0.78f);
        }

        /// <summary>
        /// Âm thanh "Bíp" của máy quét mã vạch tại quầy thanh toán.
        /// </summary>
        public void PlayBarcodeScan(Vector3? worldPos = null)
        {
            PlayClip(sfxBarcodeScanner, worldPos, 0.95f, 1.0f);
        }

        /// <summary>
        /// Âm thanh xác nhận thanh toán hóa đơn thành công.
        /// </summary>
        public void PlayCheckoutSuccess()
        {
            PlayClip(sfxCheckoutSuccess, null, 1.0f, 1.0f);
        }

        /// <summary>
        /// Âm thanh chúc mừng hoàn thành nhiệm vụ mua sắm.
        /// </summary>
        public void PlayMissionComplete()
        {
            PlayClip(sfxMissionComplete, null, 1.0f, 1.0f);
        }

        /// <summary>
        /// Âm thanh phản hồi khi bấm nút giao diện VR.
        /// </summary>
        public void PlayUIClick()
        {
            PlayClip(sfxGrabProduct, null, 0.5f, 1.35f);
        }

        public void SetBGMVolume(float volume)
        {
            bgmVolume = Mathf.Clamp01(volume);
            if (bgmSource != null)
            {
                bgmSource.volume = bgmVolume;
            }
        }

        public void SetSFXVolume(float volume)
        {
            sfxVolume = Mathf.Clamp01(volume);
            if (sfxSource != null)
            {
                sfxSource.volume = sfxVolume;
            }
        }

        private void PlayClip(AudioClip clip, Vector3? worldPos, float volumeMultiplier, float pitch)
        {
            if (clip == null)
            {
                return;
            }

            EnsureAudioSources();
            float finalVolume = Mathf.Clamp01(sfxVolume * volumeMultiplier);

            if (worldPos.HasValue)
            {
                // Phát âm thanh không gian 3D tại đúng vị trí tay cầm / giỏ hàng / máy quét
                GameObject tempAudio = new GameObject("Temp3DAudio_" + clip.name);
                tempAudio.transform.position = worldPos.Value;
                AudioSource source = tempAudio.AddComponent<AudioSource>();
                source.clip = clip;
                source.volume = finalVolume;
                source.pitch = Mathf.Clamp(pitch, 0.5f, 2f);
                source.spatialBlend = 0.75f; // Pha trộn 3D rõ hướng trong VR nhưng vẫn nghe rõ
                source.minDistance = 0.5f;
                source.maxDistance = 12f;
                source.Play();
                Destroy(tempAudio, (clip.length / Mathf.Max(0.5f, source.pitch)) + 0.1f);
            }
            else
            {
                sfxSource.pitch = Mathf.Clamp(pitch, 0.5f, 2f);
                sfxSource.PlayOneShot(clip, finalVolume);
                sfxSource.pitch = 1f;
            }
        }
    }
}
