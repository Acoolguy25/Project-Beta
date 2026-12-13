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
            if (pointsPopupBase == null) pointsPopupBase = pointsPopupPlate.anchoredPosition;
            pointsPopup.text = text;
            pointsPopupGroup.alpha = 1f;
            pointsPopupPlate.anchoredPosition = pointsPopupBase.Value;
            pointsPopupPlate.gameObject.SetActive(true);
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
                pointsPopupPlate.gameObject.SetActive(false);
                return;
            }
            float u = 1f - Mathf.Clamp01(t * 2f);
            pointsPopupPlate.anchoredPosition = pointsPopupBase.Value + Vector2.up * (pointsPopupRise * (1f - u * u));
            pointsPopupGroup.alpha = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
        }

        void SetPoints(int total, bool punch) {
            if (total == roundPoints && punch) return;
            roundPoints = total;
            // The caption rides in the same label, a space after the number, however many digits it has.
            if (pointsLabel != null) pointsLabel.text = $"{total} <size=70%><color=#{UITheme.ToRichTextHex(Theme.textMuted)}>PTS</color></size>";
            if (punch && pointsPunch != null) Punch.Scale(pointsPunch, pointsPunchSize);
        }

        void OnEvent(HS_EventBroadcast message, Channel channel) => SetEvent(message.started ? message.kind : HS_RoundEvent.None, message.seconds, true);

        /// <summary>Seconds the running map event has left (0 when none runs).</summary>
        public int EventSecondsLeft => activeEvent == HS_RoundEvent.None ? 0 : Mathf.Max(0, Mathf.CeilToInt(eventEndsAt - Time.unscaledTime));

        void SetEvent(HS_RoundEvent kind, int seconds, bool announce) {
            bool starting = kind != HS_RoundEvent.None && kind != activeEvent;
            if (kind != activeEvent) DropEventFeedback(activeEvent);
            activeEvent = kind;
            eventEndsAt = Time.unscaledTime + seconds;
            shownEventSeconds = -1;
            if (kind == HS_RoundEvent.None) {
                Show(eventChip, false);
                // A pumpkin tip held back while the event spoke can be said now.
                if (pumpkinViews.Count > 0) AnnouncePumpkins();
                return;
            }
            eventIcon.sprite = EventIcon(kind);
            eventIcon.color = EventColor(kind);
            // A new event's chip waits for its title headline to go, with the help toast (see Update).
            Show(eventChip, !(starting && announce));
            RefreshEventChip();
            if (!starting || !announce) return;
            GameSfx.Play(eventSound);
            // The headline carries the event's help, so the player gets the instruction the moment it lands.
            ShowAlert(EventTitle(kind), EventColor(kind), lastHiderTextSeconds, EventIcon(kind), EventHelp(kind, MyRole));
            // Freeze: a hider's screen goes cold for a beat, so the call lands even mid-sprint.
            if (kind == HS_RoundEvent.Freeze && MyRole == HS_Role.Hider) ScreenFx.Flash(freezeFlash, flashSeconds);
            // The chip (with the same help under its name) waits for the headline to go (see Update).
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
            eventLabel.text = $"<color=#{UITheme.ToRichTextHex(EventColor(activeEvent))}>{EventTitle(activeEvent)}</color>  {clock}";
            if (eventHelp == null) return;
            // Gold Rush: the second row is the hot-and-cold read instead of the advice the headline already gave.
            eventHelp.text = warmth == HS_Warmth.None
                ? EventHelp(activeEvent, MyRole)
                : $"Gold pumpkin: <color=#{UITheme.ToRichTextHex(WarmthColor(warmth))}>{WarmthWord(warmth)}</color>";
        }

        Sprite EventIcon(HS_RoundEvent kind) => kind switch {
            HS_RoundEvent.Blackout => blackoutIcon,
            HS_RoundEvent.Frenzy => frenzyIcon,
            HS_RoundEvent.Shuffle => shuffleIcon,
            HS_RoundEvent.Freeze => freezeIcon,
            HS_RoundEvent.Golden => goldenIcon,
            HS_RoundEvent.Midnight => midnightIcon,
            _ => infoIcon,
        };

        /// <summary>The event's own colour on its headline, chip and icon, so two events never look alike.</summary>
        Color EventColor(HS_RoundEvent kind) => kind switch {
            HS_RoundEvent.Blackout => blackoutColor,
            HS_RoundEvent.Frenzy => frenzyColor,
            HS_RoundEvent.Shuffle => shuffleColor,
            HS_RoundEvent.Freeze => coldColor,
            HS_RoundEvent.Golden => goldenColor,
            HS_RoundEvent.Midnight => midnightColor,
            _ => Theme.warning,
        };

        Color WarmthColor(HS_Warmth warmth) => warmth switch {
            HS_Warmth.Hot => Theme.danger,
            HS_Warmth.Warm => Theme.warning,
            _ => coldColor,
        };

        static string WarmthWord(HS_Warmth warmth) => warmth switch {
            HS_Warmth.Hot => "hot",
            HS_Warmth.Warm => "warm",
            HS_Warmth.Cold => "cold",
            _ => "",
        };

        static string EventTitle(HS_RoundEvent kind) => kind switch {
            HS_RoundEvent.Blackout => "BLACKOUT",
            HS_RoundEvent.Frenzy => "FRENZY",
            HS_RoundEvent.Shuffle => "SHUFFLE",
            HS_RoundEvent.Freeze => "FREEZE",
            HS_RoundEvent.Golden => "GOLD RUSH",
            HS_RoundEvent.Midnight => "MIDNIGHT",
            _ => "",
        };

        string EventHelp(HS_RoundEvent kind, HS_Role me) {
            string help = BaseEventHelp(kind, me);
            // On its featured day the event pays double for its play: say which, in the daily twist's own words
            // (the blindfold and the challenges panel say the same "close calls x2").
            return kind == state.featuredEvent ? $"{help}{Separator}<color=#{UITheme.ToRichTextHex(Theme.warning)}>{HS_Daily.Bonus(kind)}</color>" : help;
        }

        /// <summary>What the event means for your side, in a few calm words (the headline already shouts its name).</summary>
        string BaseEventHelp(HS_RoundEvent kind, HS_Role me) => (kind, Seeks(me)) switch {
            (HS_RoundEvent.Blackout, false) => "Move while it's dark",
            (HS_RoundEvent.Blackout, true) when abilityBar != null && abilityBar.Owns(HS_Ability.Flashlight) => "Use your flashlight",
            (HS_RoundEvent.Blackout, true) => "Listen for footsteps",
            (HS_RoundEvent.Frenzy, false) => "Fast seekers: stay hidden",
            (HS_RoundEvent.Frenzy, true) => "You're faster: hunt",
            (HS_RoundEvent.Shuffle, false) => "Change rooms before it ends",
            (HS_RoundEvent.Shuffle, true) => "Watch the doors",
            (HS_RoundEvent.Freeze, false) => "Hold still or get pinged",
            (HS_RoundEvent.Freeze, true) => "Movers get pinged",
            (HS_RoundEvent.Golden, false) => "Find the gold pumpkin",
            (HS_RoundEvent.Golden, true) => "Snuff the gold pumpkin",
            (HS_RoundEvent.Midnight, false) => "Get behind a closed door",
            (HS_RoundEvent.Midnight, true) => "Twelve pings the open",
            _ => "",
        };
    }
}
