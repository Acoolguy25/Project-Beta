using UnityEngine;
using RyanAssets.Tools.Shared;
using RyanAssets.UI.ButtonGrid;
using System.Collections.Generic;
using RyanAssets.Input;
using RyanAssets.Characters.Client;
using TMPro;
using UnityEngine.UI;
using RyanAssets.TweenService.TweenComponents;
using RyanAssets.Tools.Client;
using RyanAssets.UI;
using RyanAssets.TweenService;
using RyanAssets.Characters.Shared;
using RyanAssets.Shared.Declarations;
using FishNet.Object;

namespace RyanAssets.Client.ClientUI.Toolbar
{
    public class ToolbarUI : ButtonGridUI<ToolBaseShared>
    {
        [SerializeField]
        public float SwitchToolDelay = 0.01f;
        float LastSwitchToolTime = float.MinValue;
        Dictionary<ToolBaseShared, Transform> toolBaseToItem = new();
        List<ToolBaseShared> orderedTools = new();
        ToolBaseShared equippedToolShared;

        [SerializeField]
        CanvasGroupController toolUI, weaponAmmoUI;
        [Tooltip("Show the equipped weapon's name on the ammo card. Off: its hotbar slot already shows its icon.")]
        [SerializeField] bool showWeaponName = false;
        [Tooltip("Pad the magazine count with grey zeros (\"007\"). Off shows just the number.")]
        [SerializeField] bool padAmmo = false;
        [Tooltip("With an endless reserve, show the magazine's size after the count (\"8 / 14\"). Off shows the count alone.")]
        [SerializeField] bool showClipSize = true;
        [Tooltip("Colour of the count while the magazine is empty (reloading).")]
        [SerializeField] Color emptyAmmoColor = new(0.94f, 0.33f, 0.31f);
        Color ammoColor;
        [Tooltip("A slot's background while its tool is in hand.")]
        [SerializeField] Color equippedSlotColor = new Color32(60, 81, 161, 219);
        [Tooltip("A slot's background otherwise.")]
        [SerializeField] Color idleSlotColor = new Color32(13, 14, 15, 219);
        [Tooltip("How long a slot takes to change colour (seconds).")]
        [SerializeField, Min(0f)] float slotFadeSeconds = 0.15f;
        TextMeshProUGUI weaponTitleText;
        GameObject ammoSlash;
        TextMeshProUGUI currentAmmoText, maxAmmoText;
        GameObject maxAmmoFinite, maxAmmoInfinte;
        /// <summary>Names of the ammo card's parts (kept by ToolbarAuthoring when it restyles the card).</summary>
        public const string TitleName = "Title", CurrentAmmoName = "CurrentAmmo", SlashName = "Slash",
            MaxAmmoFiniteName = "MaxAmmoFinite", MaxAmmoInfiniteName = "MaxAmmoInfinite";

        /// <summary>The tool bar on screen, for games that hide or restyle it (null until one wakes).</summary>
        public static ToolbarUI Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetInstance() => Instance = null;

        protected override void Awake() {
            base.Awake();
            Instance = this;
        }

        protected override void Start()
        {
            base.Start();
            // By name, so the card's layout (ToolbarAuthoring) may order and add parts freely.
            Transform card = weaponAmmoUI.transform;
            weaponTitleText = card.Find(TitleName).GetComponent<TextMeshProUGUI>();
            currentAmmoText = card.Find(CurrentAmmoName).GetComponent<TextMeshProUGUI>();
            maxAmmoFinite = card.Find(MaxAmmoFiniteName).gameObject;
            maxAmmoText = maxAmmoFinite.GetComponent<TextMeshProUGUI>();
            maxAmmoInfinte = card.Find(MaxAmmoInfiniteName).gameObject;
            ammoSlash = card.Find(SlashName).gameObject;
            ammoColor = currentAmmoText.color;
            weaponTitleText.gameObject.SetActive(showWeaponName);

            ToolBaseShared.createStaticEvent += OnToolCreated;
            ToolBaseShared.destroyStaticEvent += OnToolRemoved;
            OnCreatePrefab += OnAddPrefab;
            OnClickPrefab += OnPrefabClicked;
            ToolControls.toolBarHotkeyPressed += OnActivateToolPressed;
            LocalPlayer.OnCharacterAdded.Subscribe(OnCharacterAdded);
            LocalPlayer.OnCharacterRemoved += OnCharacterRemoved;
            if (LocalPlayer.Character != null) {
                foreach (ToolBaseShared tool in LocalPlayer.Character.GetComponentsInChildren<ToolBaseShared>(true)) {
                    OnToolCreated(tool);
                }
            }
        }
        protected override void OnDestroy() {
            base.OnDestroy();
            if (Instance == this) Instance = null;
            LocalPlayer.OnCharacterAdded.Unsubscribe(OnCharacterAdded);
            LocalPlayer.OnCharacterRemoved -= OnCharacterRemoved;
            if (LocalPlayer.Character != null) {
                LocalPlayer.Character.OnDied -= OnCharacterDied;
                LocalPlayer.Character.OnRevive -= OnCharacterRevived;
            }
        }
        void OnCharacterAdded(LocalCharacter character) {
            toolUI.SetVisible(true);
            character.OnDied += OnCharacterDied;
            character.OnRevive += OnCharacterRevived;
        }
        void OnCharacterDied(DamageType damageType, IEntity sourceEntity) {
            toolUI.SetVisible(false);
        }
        void OnCharacterRevived() {
            toolUI.SetVisible(true);
        }
        void OnCharacterRemoved(LocalCharacter character) {
            if (character != null) {
                character.OnDied -= OnCharacterDied;
                character.OnRevive -= OnCharacterRevived;
            }
            toolUI.SetVisible(false);
        }
        void OnToolCreated(ToolBaseShared tool) {
            if (tool.IsOwner) {
                orderedTools.Add(tool);
                AddPrefab(tool, orderedTools.Count - 1);
            }
        }
        void OnToolRemoved(ToolBaseShared tool) {
            if (toolBaseToItem.TryGetValue(tool, out Transform prefabClone) && prefabClone != null) {
                RemovePrefab(prefabClone);
                toolBaseToItem.Remove(tool);
            }
            orderedTools.Remove(tool);
        }
        void OnAddPrefab(GameObject prefabClone, ToolBaseShared toolBase) {
            // ListGrid creates entries asynchronously. The tool can be despawned before
            // its creation callback runs, leaving this managed reference pointing to a
            // destroyed Unity object.
            if (toolBase == null || !orderedTools.Contains(toolBase)) {
                RemovePrefab(prefabClone.transform);
                return;
            }

            ToolBaseClient baseClient = toolBase.GetComponent<ToolBaseClient>();
            UnityEngine.Assertions.Assert.IsNotNull(baseClient, $"ToolBaseShared {toolBase.name} does not have a ToolBaseClient component.");
            Image backingImage = prefabClone.GetComponent<Image>();
            backingImage.color = idleSlotColor;
            prefabClone.transform.GetChild(0).GetComponent<Image>().sprite = toolBase.toolImage;
            Image sliderImage = prefabClone.transform.GetChild(1).GetComponent<Image>();
            prefabClone.transform.GetChild(2).GetComponent<TextMeshProUGUI>().text = (orderedTools.FindIndex(t => t == toolBase) + 1).ToString();
            toolBaseToItem.Add(toolBase, prefabClone.transform);
            toolBase.equippedEvent += (ToolBaseShared _) => {
                TweenImage.ColorImage(backingImage, slotFadeSeconds, equippedSlotColor);
                equippedToolShared = toolBase;

                weaponTitleText.text = toolBase.toolName;
                RefreshCurrentAmmoUI();
                RefreshMaxAmmoUI();
            };
            toolBase.unequippedEvent += (ToolBaseShared _) => {
                TweenImage.ColorImage(backingImage, slotFadeSeconds, idleSlotColor);
                equippedToolShared = null;
                RefreshCurrentAmmoUI();
                RefreshMaxAmmoUI();
            };
            // The magazine's size can change with the count (a new gun or loadout), so both refresh.
            toolBase.currentAmmoEvent += (int ammo) => { RefreshCurrentAmmoUI(); RefreshMaxAmmoUI(); };
            toolBase.maxAmmoEvent += (int ammo) => RefreshMaxAmmoUI();
            baseClient.onCooldownChangeEvent += (float start, float stop) => {
                if (sliderImage == null)
                    return;
                TweenManager.Instance.ClearTweens(sliderImage.rectTransform);
                float duration = (stop - start) * 1.15f;
                sliderImage.rectTransform.anchorMax = new Vector2(1, 1);
                TweenRectTransform.AnchorTween(sliderImage.rectTransform, duration, new Vector2(0f, 0f), new Vector2(1f, 0f));
            };
            sliderImage.rectTransform.anchorMax = new Vector2(1, 0);
        }
        private const string LeadingZeroColor = "#545454BC"; // Grey

        private string FormatAmmo(int ammo) {
            ammo = Mathf.Clamp(ammo, 0, 999);
            if (!padAmmo)
                return ammo.ToString();

            string text = (ammo == 0)? "": ammo.ToString();
            int leadingZeros = 3 - text.Length;

            if (leadingZeros <= 0)
                return text;

            return $"<color={LeadingZeroColor}>{new string('0', leadingZeros)}</color>{text}";
        }
        void RefreshCurrentAmmoUI() {
            if (weaponAmmoUI)
                weaponAmmoUI.SetVisible(equippedToolShared != null && equippedToolShared.currentAmmo >= 0);
            if (equippedToolShared) {
                currentAmmoText.text = FormatAmmo(equippedToolShared.currentAmmo);
                currentAmmoText.color = equippedToolShared.currentAmmo == 0 ? emptyAmmoColor : ammoColor;
            }

        }
        void RefreshMaxAmmoUI() {
            if (equippedToolShared) {
                bool finite = equippedToolShared.currentStoredAmmo >= 0;
                // An endless reserve is the usual case: the card then shows the magazine's size, or the count alone.
                bool clip = !finite && showClipSize && equippedToolShared.maxClipAmmo > 0;
                maxAmmoText.text = finite ? FormatAmmo(equippedToolShared.currentStoredAmmo) : clip ? equippedToolShared.maxClipAmmo.ToString() : string.Empty;
                maxAmmoFinite.SetActive(finite || clip);
                maxAmmoInfinte.SetActive(false);
                ammoSlash.SetActive(finite || clip);
            }
        }
        void OnPrefabClicked(GameObject prefabClone, ToolBaseShared toolBase) {
            if (LastSwitchToolTime + SwitchToolDelay > Time.time)
                return;
            LastSwitchToolTime = Time.time;
            if (LocalPlayer.Character.Equipped(toolBase))
                LocalPlayer.Character.SwitchTool(null);
            else
                LocalPlayer.Character.SwitchTool(toolBase);
        }
        void OnActivateToolPressed(int toolNumber) {
            if (toolNumber < 0 || toolNumber > toolBaseToItem.Count)
                return;
            Transform target = contentTarget.transform.GetChild(toolNumber - 1);
            target.GetComponent<Button>().onClick.Invoke(); // fake a click
        }
    }
}
