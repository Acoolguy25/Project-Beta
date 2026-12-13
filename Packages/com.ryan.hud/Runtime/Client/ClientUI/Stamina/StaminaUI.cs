using RyanAssets.Characters.Client;
using RyanAssets.Characters.Shared;
using RyanAssets.Shared.Declarations;
using RyanAssets.TweenService.TweenComponents;
using RyanAssets.UI;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace RyanAssets.Client.ClientUI.Stamina {
    public class StaminaUI : MonoBehaviour {
        [SerializeField]
        Image staminaSlider;
        [SerializeField, Min(0f), Tooltip("How long the bar remains visible after stamina reaches its maximum.")]
        float fullStaminaFadeDelay = 1f;
        [SerializeField, Min(0f), Tooltip("How long the stamina bar takes to fade in or out.")]
        float visibilityFadeDuration = 0.5f;
        LocalCharacter localCharacter;
        CanvasGroupController canvasGroupController;
        bool wantVisible;

        static bool suppressed;
        static event System.Action SuppressedChanged;

        /// <summary>
        /// Hides the bar whatever the stamina, for a screen that owns the bottom of the view (a game's results).
        /// Set it back to false when that screen closes.
        /// </summary>
        public static bool Suppressed {
            get => suppressed;
            set {
                if (suppressed == value) return;
                suppressed = value;
                SuppressedChanged?.Invoke();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() {
            suppressed = false;
            SuppressedChanged = null;
        }

        Coroutine fullStaminaFadeCoroutine;
        void Start() {
            canvasGroupController = GetComponent<CanvasGroupController>();
            SetVisible();
            LocalPlayer.OnCharacterAdded.Subscribe(OnCharacterAdded);
            LocalPlayer.OnCharacterRemoved += OnCharacterRemoved;
            StaminaController.StaminaChanged += OnStaminaChanged;
            SuppressedChanged += OnSuppressedChanged;
        }

        // Hiding the bar can switch its GameObject off (the canvas group controller does at alpha 0), which stops the
        // full-stamina fade without clearing its handle; the bar then stayed up at full stamina for the rest of the round.
        void OnDisable() => fullStaminaFadeCoroutine = null;

        void OnSuppressedChanged() {
            // Back from a screen that owned the view: a full bar has nothing to say, so it stays hidden rather than
            // coming back (for good, if its fade had been cut off) or flashing up for its fade delay.
            if (!suppressed && StaminaFull) {
                CancelFullStaminaFade();
                wantVisible = false;
            }
            ApplyVisible();
            if (!suppressed)
                UpdateVisibilityForStamina();
        }

        static bool StaminaFull => StaminaController.StaminaLoaded && StaminaController.Stamina >= StaminaController.MaxStamina;
        private void OnDestroy() {
            SuppressedChanged -= OnSuppressedChanged;
            StaminaController.StaminaChanged -= OnStaminaChanged;
            LocalPlayer.OnCharacterAdded.Unsubscribe(OnCharacterAdded);
            LocalPlayer.OnCharacterRemoved -= OnCharacterRemoved;
            if (localCharacter != null) {
                localCharacter.OnDied -= OnCharacterDied;
                localCharacter.OnRevive -= OnCharacterRevived;
            }
            CancelFullStaminaFade();
        }
        void OnCharacterAdded(LocalCharacter character) {
            localCharacter = character.GetComponent<LocalCharacter>();
            //localCharacter.StaminaChanged += (_) => OnStaminaChanged(false);
            localCharacter.OnDied += OnCharacterDied;
            localCharacter.OnRevive += OnCharacterRevived;
            OnStaminaChanged(true);
            SetVisible(true);
            UpdateVisibilityForStamina();
        }
        void OnCharacterDied(RyanAssets.Shared.Declarations.DamageType source, IEntity sourceEntity) {
            CancelFullStaminaFade();
            SetVisible();
        }
        void OnCharacterRevived() {
            OnStaminaChanged(true);
            SetVisible(true);
            UpdateVisibilityForStamina();
        }
        void OnCharacterRemoved(LocalCharacter oldCharacter) {
            if (oldCharacter != null) {
                oldCharacter.OnDied -= OnCharacterDied;
                oldCharacter.OnRevive -= OnCharacterRevived;
            }
            if (localCharacter == oldCharacter)
                localCharacter = null;
            CancelFullStaminaFade();
            SetVisible();
        }
        void SetVisible(bool visible = false) {
            wantVisible = visible;
            ApplyVisible();
        }

        void ApplyVisible() {
            // Suppressed means another screen owns the bottom of the view now: go at once, not over its first frames.
            if (canvasGroupController != null)
                canvasGroupController.SetVisible(wantVisible && !suppressed, suppressed ? 0f : visibilityFadeDuration);
        }
        void OnStaminaChanged(float newStamina) {
            OnStaminaChanged(false);
            UpdateVisibilityForStamina();
        }
        void OnStaminaChanged(bool Instant) {
            //TweenRectTransform.AnchorTween(staminaSlider.rectTransform, Instant ? 0 : 0.25f, Vector2.zero, new Vector2(localCharacter.Stamina / localCharacter.MaxStamina.Value, 1));
            if (!StaminaController.StaminaLoaded)
                return;
            // Always keep it instant
            staminaSlider.rectTransform.anchorMax = new Vector2(StaminaController.Stamina / StaminaController.MaxStamina, 1);
        }
        void UpdateVisibilityForStamina() {
            if (!StaminaController.StaminaLoaded || !StaminaController.StaminaEnabled)
                return;

            if (StaminaController.Stamina >= StaminaController.MaxStamina) {
                // An inactive bar cannot run the fade: a full one simply stays hidden.
                if (!isActiveAndEnabled) {
                    SetVisible();
                    return;
                }
                if (fullStaminaFadeCoroutine == null)
                    fullStaminaFadeCoroutine = StartCoroutine(FadeAfterFullStaminaDelay());
                return;
            }

            CancelFullStaminaFade();
            SetVisible(true);
        }
        IEnumerator FadeAfterFullStaminaDelay() {
            yield return new WaitForSeconds(fullStaminaFadeDelay);
            fullStaminaFadeCoroutine = null;
            if (StaminaController.StaminaLoaded && StaminaController.StaminaEnabled && StaminaController.Stamina >= StaminaController.MaxStamina)
                SetVisible();
        }
        void CancelFullStaminaFade() {
            if (fullStaminaFadeCoroutine == null)
                return;
            StopCoroutine(fullStaminaFadeCoroutine);
            fullStaminaFadeCoroutine = null;
        }
    }
}
