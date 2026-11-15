using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CucumberClicker.UI
{
    /// <summary>The big tappable cucumber. Every finger that touches it counts as a tap.</summary>
    [RequireComponent(typeof(Image))]
    public class CucumberButton : MonoBehaviour, IPointerDownHandler
    {
        [SerializeField] private FloatingTextSpawner floatingText;
        [SerializeField] private UIBurst burst;
        [SerializeField] private TextMeshProUGUI tapPowerLabel;
        [SerializeField] private Color floatingTextColor = new Color(0.2f, 0.55f, 0.15f);
        [Range(0, 1)] [SerializeField] private float alphaHitThreshold = 0.1f;

        [Header("Sound")]
        [SerializeField] private AudioClip tapSound;
        [Range(0, 1)] [SerializeField] private float tapVolume = 0.8f;
        [Tooltip("Random pitch spread so rapid taps don't sound robotic.")]
        [Range(0, 0.5f)] [SerializeField] private float pitchVariation = 0.08f;

        [Header("Animation")]
        [SerializeField] private float squashDuration = 0.15f;
        [SerializeField] private float idleDelay = 3f;
        [SerializeField] private float breathAmount = 0.03f;
        [SerializeField] private float breathPeriod = 2f;

        [Header("Toughness (grows with Stronger Hands level)")]
        [Tooltip("Scale at max Stronger Hands level. Kept small so it still fits above the drawer.")]
        [SerializeField] private float maxToughScale = 1.1f;
        [Tooltip("Sprite tint at max level: darker, deeper green.")]
        [SerializeField] private Color maxToughTint = new Color(0.6f, 0.78f, 0.5f);
        [Tooltip("How much of the squash is left at max level. Tougher cucumbers barely give.")]
        [Range(0, 1)] [SerializeField] private float maxToughSquash = 0.35f;
        [Tooltip("Seconds to ease into the new look after an upgrade.")]
        [SerializeField] private float toughenDuration = 0.4f;

        private Image image;
        private AudioSource audioSource;
        private bool interactable = true;
        private float squashTime = float.MaxValue;
        private float lastTapTime;
        private float breathTime;
        private double shownTapPower = -1;
        private float toughness = -1; // 0 = level 0, 1 = max level. -1 = not set yet.

        private void Awake()
        {
            image = GetComponent<Image>();
            // Transparent corners of the sprite don't count as taps (texture must be Read/Write enabled).
            image.alphaHitTestMinimumThreshold = alphaHitThreshold;
            lastTapTime = Time.unscaledTime;

            if (tapSound != null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                // Scenes built before sound existed have no listener, so nothing would be heard.
                if (FindAnyObjectByType<AudioListener>() == null)
                    (Camera.main != null ? Camera.main.gameObject : gameObject).AddComponent<AudioListener>();
            }
        }

        public void SetInteractable(bool value)
        {
            interactable = value;
            if (image == null) image = GetComponent<Image>();
            image.raycastTarget = value;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!interactable) return;

            double gained = GameManager.Instance.Tap();
            if (gained <= 0) return;

            squashTime = 0;
            lastTapTime = Time.unscaledTime;
            floatingText.SpawnAtScreen(eventData.position, Strings.FloatingGain(NumberFormatter.Format(gained)), floatingTextColor);
            burst.PlayAtScreen(eventData.position);
            Haptics.Light();
            PlayTapSound();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            squashTime += dt;

            UpdateToughness(dt);

            // Squash-and-stretch: 1 -> 0.9 -> 1.05 -> 1 on Y, opposite on X. Tougher cucumbers squash less.
            float s = 1 + (SquashCurve(squashTime / squashDuration) - 1) * Mathf.Lerp(1, maxToughSquash, toughness);
            var scale = new Vector3(2 - s, s, 1) * Mathf.Lerp(1, maxToughScale, toughness);

            if (Time.unscaledTime - lastTapTime > idleDelay)
            {
                breathTime += dt;
                float breath = 1 + breathAmount * (0.5f - 0.5f * Mathf.Cos(breathTime / breathPeriod * Mathf.PI * 2));
                scale *= breath;
            }
            else
            {
                breathTime = 0;
            }

            transform.localScale = scale;

            double tapPower = GameManager.Instance.TapPower;
            if (tapPowerLabel != null && tapPower != shownTapPower)
            {
                shownTapPower = tapPower;
                tapPowerLabel.text = Strings.PerTap(NumberFormatter.Format(tapPower));
            }
        }

        private void PlayTapSound()
        {
            float volume = tapVolume * SoundSettings.Sound;
            if (audioSource == null || volume <= 0) return;
            audioSource.pitch = 1 + Random.Range(-pitchVariation, pitchVariation);
            audioSource.PlayOneShot(tapSound, volume);
        }

        /// <summary>Eases the look toward the current Stronger Hands level: bigger, darker, stiffer.</summary>
        private void UpdateToughness(float dt)
        {
            ShopItem hands = GameManager.Instance.Upgrades.Find(UpgradeEffect.TapPower);
            float target = hands == null || hands.MaxLevel <= 0 ? 0 : Mathf.Clamp01((float)hands.Level / hands.MaxLevel);

            // Snap on the first frame (e.g. loading a save); ease after an upgrade.
            toughness = toughness < 0 ? target : Mathf.MoveTowards(toughness, target, dt / Mathf.Max(0.01f, toughenDuration));
            image.color = Color.Lerp(Color.white, maxToughTint, toughness);
        }

        private static float SquashCurve(float t)
        {
            if (t >= 1) return 1;
            if (t < 1f / 3) return Mathf.SmoothStep(1f, 0.9f, t * 3);
            if (t < 2f / 3) return Mathf.SmoothStep(0.9f, 1.05f, t * 3 - 1);
            return Mathf.SmoothStep(1.05f, 1f, t * 3 - 2);
        }
    }
}
