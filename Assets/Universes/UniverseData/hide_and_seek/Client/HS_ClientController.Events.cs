using System.Collections.Generic;
using System.Linq;
using System.Text;
using FishNet;
using FishNet.Managing.Client;
using FishNet.Transporting;
using RyanAssets.Characters.Client;
using RyanAssets.Characters.Shared;
using RyanAssets.Client.ClientUI.NameTag;
using RyanAssets.GameFeel;
using RyanAssets.Input;
using RyanAssets.Retention.Client;
using RyanAssets.Rounds;
using RyanAssets.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;


namespace Universes.UniverseData.hide_and_seek.Client {
    /// <summary>HUD controller, round points and map events: the points chip and popup, the event chip, title and help.</summary>
    public sealed partial class HS_ClientController {
        void OnPoints(HS_PointsBroadcast message, Channel channel) {
            SetPoints(message.total, true);
            if (!message.highlight) return;
            GameSfx.Play(pointsSound);
            ShowPointsPopup($"+{message.points} {message.reason}");
        }

        void ShowPointsPopup(string text) {
            if (pointsPopup == null) return;
            // One popup at a time: a second award in the same moment waits its turn (AnimatePointsPopup starts it).
            if (pointsPopupAt >= 0f && Time.unscaledTime - pointsPopupAt < pointsPopupMinSeconds) {
                // A tag can pay four awards at once: keep the newest few, so the last popup is not seconds behind.
                if (pointsPopupQueue.Count >= PointsPopupQueueLimit) pointsPopupQueue.Dequeue();
                pointsPopupQueue.Enqueue(text);
                return;
            }
            StartPointsPopup(text);
        }

        void StartPointsPopup(string text) {
            if (pointsPopupBase == null) pointsPopupBase = pointsPopup.rectTransform.anchoredPosition;
            pointsPopup.text = text;
            pointsPopup.alpha = 1f;
            pointsPopup.rectTransform.anchoredPosition = pointsPopupBase.Value;
            pointsPopup.gameObject.SetActive(true);
            pointsPopupAt = Time.unscaledTime;
        }

        /// <summary>Rises and fades the points popup: it eases up over the first half and fades over the last 40%.</summary>
        void AnimatePointsPopup() {
            if (pointsPopup == null || pointsPopupAt < 0f) return;
            float t = (Time.unscaledTime - pointsPopupAt) / pointsPopupSeconds;
            // Next in line once this one has had its moment, or as soon as it ends (whatever the tuning says).
            if (pointsPopupQueue.Count > 0 && (Time.unscaledTime - pointsPopupAt >= pointsPopupMinSeconds || t >= 1f)) {
                StartPointsPopup(pointsPopupQueue.Dequeue());
                return;
            }
            if (t >= 1f) {
                pointsPopupAt = -1f;
                pointsPopup.gameObject.SetActive(false);
                return;
            }
            float u = 1f - Mathf.Clamp01(t * 2f);
            pointsPopup.rectTransform.anchoredPosition = pointsPopupBase.Value + Vector2.up * (pointsPopupRise * (1f - u * u));
            pointsPopup.alpha = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
        }

        void SetPoints(int total, bool punch) {
            if (total == roundPoints && punch) return;
            roundPoints = total;
            if (pointsLabel != null) pointsLabel.text = total.ToString();
            if (punch && pointsPunch != null) Punch.Scale(pointsPunch, pointsPunchSize);
        }

        void OnEvent(HS_EventBroadcast message, Channel channel) => SetEvent(message.started ? message.kind : HS_RoundEvent.None, message.seconds, true);

        int EventSecondsLeft => activeEvent == HS_RoundEvent.None ? 0 : Mathf.Max(0, Mathf.CeilToInt(eventEndsAt - Time.unscaledTime));

        void SetEvent(HS_RoundEvent kind, int seconds, bool announce) {
            bool starting = kind != HS_RoundEvent.None && kind != activeEvent;
            if (kind != activeEvent) DropEventFeedback(activeEvent);
            activeEvent = kind;
            eventEndsAt = Time.unscaledTime + seconds;
            shownEventSeconds = -1;
            if (kind == HS_RoundEvent.None) {
                Show(eventChip, false);
                return;
            }
            eventIcon.sprite = EventIcon(kind);
            eventIcon.color = EventColor(kind);
            // A new event's chip waits for its title headline to go, with the help toast (see Update).
            Show(eventChip, !(starting && announce));
            RefreshEventChip();
            if (!starting || !announce) return;
            GameSfx.Play(eventSound);
            ShowAlert(EventTitle(kind), EventColor(kind), lastHiderTextSeconds);
            // Freeze: a hider's screen goes cold for a beat, so the call lands even mid-sprint.
            if (kind == HS_RoundEvent.Freeze && MyRole == HS_Role.Hider) ScreenFx.Flash(freezeFlash, flashSeconds);
            // The help toast waits for the title to go (see Update).
            eventToastKind = kind;
            eventToastAt = Time.unscaledTime + lastHiderTextSeconds;
        }

        void RefreshEventChip() {
            if (activeEvent == HS_RoundEvent.None || eventLabel == null) return;
            int left = EventSecondsLeft;
            // Gold Rush plays hot and cold: the chip says how close you are to the gold pumpkin.
            HS_Warmth warmth = activeEvent == HS_RoundEvent.Golden ? GoldWarmth() : HS_Warmth.None;
            if (left == shownEventSeconds && warmth == shownWarmth) return;
            shownEventSeconds = left;
            shownWarmth = warmth;
            string clock = $"<color=#{UITheme.ToRichTextHex(Theme.textSecondary)}>{RoundFormat.Clock(left)}</color>";
            string title = $"<color=#{UITheme.ToRichTextHex(EventColor(activeEvent))}>{EventTitle(activeEvent)}</color>";
            eventLabel.text = warmth == HS_Warmth.None
                ? $"{title}  {clock}"
                : $"{title}  <color=#{UITheme.ToRichTextHex(WarmthColor(warmth))}>{WarmthWord(warmth)}</color>  {clock}";
        }

        Sprite EventIcon(HS_RoundEvent kind) => kind switch {
            HS_RoundEvent.Blackout => blackoutIcon,
            HS_RoundEvent.Frenzy => frenzyIcon,
            HS_RoundEvent.Shuffle => shuffleIcon,
            HS_RoundEvent.Freeze => freezeIcon,
            HS_RoundEvent.Golden => goldenIcon,
            _ => infoIcon,
        };

        /// <summary>The event's own colour on its title, chip and icon: cold blue for Freeze, gold for Gold Rush, else warning.</summary>
        Color EventColor(HS_RoundEvent kind) => kind switch {
            HS_RoundEvent.Freeze => coldColor,
            HS_RoundEvent.Golden => goldenColor,
            _ => Theme.warning,
        };

        Color WarmthColor(HS_Warmth warmth) => warmth switch {
            HS_Warmth.Hot => Theme.danger,
            HS_Warmth.Warm => Theme.warning,
            _ => coldColor,
        };

        static string WarmthWord(HS_Warmth warmth) => warmth switch {
            HS_Warmth.Hot => "HOT",
            HS_Warmth.Warm => "WARM",
            HS_Warmth.Cold => "COLD",
            _ => "",
        };

        static string EventTitle(HS_RoundEvent kind) => kind switch {
            HS_RoundEvent.Blackout => "BLACKOUT",
            HS_RoundEvent.Frenzy => "FRENZY",
            HS_RoundEvent.Shuffle => "SHUFFLE",
            HS_RoundEvent.Freeze => "FREEZE",
            HS_RoundEvent.Golden => "GOLD RUSH",
            _ => "",
        };

        string EventHelp(HS_RoundEvent kind, HS_Role me) {
            string help = BaseEventHelp(kind, me);
            // On its featured day the event pays double for its play: say so.
            return kind == state.featuredEvent ? $"{help}  <color=#{UITheme.ToRichTextHex(Theme.warning)}>x2</color>" : help;
        }

        string BaseEventHelp(HS_RoundEvent kind, HS_Role me) => (kind, Seeks(me)) switch {
            (HS_RoundEvent.Blackout, false) => "Sneak!",
            (HS_RoundEvent.Blackout, true) when abilityBar != null && abilityBar.Owns(HS_Ability.Flashlight) => "Use your flashlight",
            (HS_RoundEvent.Blackout, true) => "Listen...",
            (HS_RoundEvent.Frenzy, false) => "Fast seekers! Stay put",
            (HS_RoundEvent.Frenzy, true) => "Speed boost! Hunt",
            (HS_RoundEvent.Shuffle, false) => "Change rooms!",
            (HS_RoundEvent.Shuffle, true) => "Watch the doors",
            (HS_RoundEvent.Freeze, false) => "Don't move!",
            (HS_RoundEvent.Freeze, true) => "Movers get pinged",
            (HS_RoundEvent.Golden, false) => "Find the gold pumpkin!",
            (HS_RoundEvent.Golden, true) => "Snuff the gold first",
            _ => "",
        };
    }
}
