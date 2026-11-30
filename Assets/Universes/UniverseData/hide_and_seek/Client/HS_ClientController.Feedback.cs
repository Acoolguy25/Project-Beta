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
    /// <summary>HUD controller, feedback widgets: the tag feed, ping markers, the round timer, the alert and the toast.</summary>
    public sealed partial class HS_ClientController {
        void ClearFeed() {
            while (feed.Count > 0) {
                var row = feed.Dequeue().row;
                if (row != null) Destroy(row.gameObject);
            }
        }

        void StopBeacons() {
            foreach (var beacon in beacons) beacon.Stop();
            beacons.Clear();
        }

        void AddFeed(string text, Sprite icon) {
            var row = Instantiate(feedTemplate, feedList);
            row.gameObject.SetActive(true);
            row.Set(text, icon);
            row.transform.SetAsFirstSibling();
            feed.Enqueue((row, Time.unscaledTime + feedSeconds));
        }

        void ClearPings() {
            foreach (var p in pings) if (p.marker != null) Destroy(p.marker);
            pings.Clear();
        }

        void RefreshTimer() {
            bool timed = state.phase is HS_Phase.Intermission or HS_Phase.Hiding or HS_Phase.Seeking or HS_Phase.Results;
            int left = Mathf.Max(0, state.secondsLeft - Mathf.FloorToInt(Time.unscaledTime - stateAt));
            int clock = timed ? left : -2;
            if (clock != shownClock) {
                shownClock = clock;
                timerLabel.text = timed ? RoundFormat.Clock(left) : "--:--";
            }
            timerFill.fillAmount = timed && state.phaseSeconds > 0 ? Mathf.Clamp01((left - (Time.unscaledTime - stateAt) % 1f) / state.phaseSeconds) : 0f;
            if (state.phase == HS_Phase.Hiding) TickCountdown(left);
            else lastTickSecond = -1;
        }

        /// <summary>Blind seekers hear every second tick by; everyone hears the last few seconds beep.</summary>
        void TickCountdown(int left) {
            if (left == lastTickSecond || left <= 0) return;
            bool first = lastTickSecond < 0;
            lastTickSecond = left;
            if (blindfold.activeSelf) blindCountdown.text = left.ToString();
            if (first) return;
            if (left <= countdownBeepsFrom) GameSfx.Play(SfxCue.CountdownBeep);
            else if (blindfold.activeSelf) GameSfx.Play(blindTick);
        }

        /// <summary>
        /// The headline card: <paramref name="icon"/> in white on a disc of <paramref name="color"/>, the word in that
        /// colour (at <paramref name="titleScale"/> times its authored size: GO is the round's loudest word), and an
        /// optional line under it.
        /// </summary>
        void ShowAlert(string message, Color color, float seconds, Sprite icon, string subline = "", float titleScale = 1f) {
            if (alert == null) return;
            if (alertTitleSize <= 0f) {
                alertTitleSize = alertLabel.fontSize;
                alertTitleLayout = alertLabel.GetComponent<LayoutElement>();
                alertTitleHeight = alertTitleLayout != null ? alertTitleLayout.preferredHeight : 0f;
            }
            alertLabel.fontSize = alertTitleSize * titleScale;
            if (alertTitleLayout != null) {
                // The row's height is pinned (layout groups would clamp the label to its old size): scale it with the word.
                float height = alertTitleHeight * titleScale;
                alertTitleLayout.preferredHeight = alertTitleLayout.minHeight = alertTitleLayout.maxHeight = height;
            }
            alertLabel.text = message;
            alertLabel.color = color;
            alertSubline.text = subline;
            alertSubline.gameObject.SetActive(!string.IsNullOrEmpty(subline));
            alertIcon.sprite = icon != null ? icon : infoIcon;
            alertIcon.color = GlyphOn(color);
            alertBadge.color = new Color(color.r, color.g, color.b, alertBadge.color.a);
            PauseToast();
            alertAt = Time.unscaledTime;
            alertUntil = alertAt + seconds;
            Show(alert, true, 0.08f);
        }

        /// <summary>Takes the headline card down at once.</summary>
        void HideAlert() {
            if (alertAt < 0f) return;
            Show(alert, false, 0f);
            alertAt = -1f;
        }

        /// <summary>Pops the alert in (overshoot to full size) and fades it when its time is up.</summary>
        void RefreshAlert() {
            if (alertAt < 0f) return;
            float age = Time.unscaledTime - alertAt;
            float t = Mathf.Clamp01(age / alertPopSeconds);
            alertCard.localScale = Vector3.one * Mathf.LerpUnclamped(alertPopScale, 1f, 1f - (1f - t) * (1f - t));
            if (Time.unscaledTime > alertUntil) {
                Show(alert, false);
                alertAt = -1f;
            }
        }

        /// <summary>
        /// Sizes the toast's text for <paramref name="message"/>: one line at the authored size when it fits in
        /// <see cref="toastTextMaxWidth"/> (so the icon stays next to it), otherwise two lines at a smaller size.
        /// </summary>
        void FitToastText(string message) {
            if (toastFontSize <= 0f) toastFontSize = toastLabel.fontSize;
            if (toastLayout == null && !toastLabel.TryGetComponent(out toastLayout)) toastLayout = toastLabel.gameObject.AddComponent<LayoutElement>();
            toastLabel.enableAutoSizing = false;
            toastLabel.fontSize = toastFontSize;
            float width = toastLabel.GetPreferredValues(message, float.PositiveInfinity, float.PositiveInfinity).x;
            bool wrap = width > toastTextMaxWidth;
            toastLabel.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            if (wrap) toastLabel.fontSize = Mathf.Min(toastFontSize, toastWrappedFontSize);
            toastLayout.preferredWidth = wrap ? toastTextMaxWidth : width;
        }

        /// <summary>
        /// Shows a toast, or queues it while a headline (GO!, an event title, LAST HIDER) is up or the current toast
        /// is still fresh, so two lines never stack or swap before they can be read. A toast tied to a map event
        /// (<paramref name="during"/>) is dropped if that event is over by its turn, and leaves when the event ends.
        /// </summary>
        void Toast(string message, Sprite icon, SfxSound sound, float seconds, HS_RoundEvent during = HS_RoundEvent.None, Color? iconColor = null) {
            Color tint = iconColor ?? Theme.warning;
            if (ToastBusy) {
                if (toastQueue.Count >= ToastQueueLimit) toastQueue.Dequeue();
                toastQueue.Enqueue((message, icon, tint, sound, seconds, during));
                return;
            }
            ShowToast(message, icon, tint, sound, seconds, during);
        }

        /// <summary>
        /// A headline is up, the shop window is open (a toast would show through it), or the toast on screen has
        /// been there less than <see cref="toastMinSeconds"/>.
        /// </summary>
        bool ToastBusy => alertAt >= 0f || (shopPanel != null && shopPanel.IsOpen)
            || (toast.isVisible && Time.unscaledTime < toastShownAt + toastMinSeconds && Time.unscaledTime < toastUntil);

        void FlushToastQueue() {
            while (toastQueue.Count > 0 && !ToastBusy) {
                var (message, icon, tint, sound, seconds, during) = toastQueue.Dequeue();
                if (during != HS_RoundEvent.None && during != activeEvent) continue; // its event is over: stale
                ShowToast(message, icon, tint, sound, seconds, during);
                return;
            }
        }

        /// <summary>
        /// A map event ended: its title headline and help toast go with it, whether on screen or still waiting, so
        /// nothing tells you to find a gold pumpkin somebody just took.
        /// </summary>
        void DropEventFeedback(HS_RoundEvent ended) {
            if (ended == HS_RoundEvent.None) return;
            if (alertAt >= 0f && alertLabel.text == EventTitle(ended)) {
                // Cut at once: the take's own word (GOLD!) is about to fill the same spot.
                Show(alert, false, 0f);
                alertAt = -1f;
            }
            if (eventToastKind == ended) eventToastAt = -1f;
            if (toastEvent == ended && toast.isVisible) {
                toastUntil = Time.unscaledTime;
                Show(toast, false, toastFadeOutSeconds);
            }
            int count = toastQueue.Count;
            for (int i = 0; i < count; i++) {
                var entry = toastQueue.Dequeue();
                if (entry.during != ended) toastQueue.Enqueue(entry);
            }
        }

        /// <summary>
        /// A headline card takes the screen: the toast on it steps aside and, if it still had a while to run, waits
        /// at the front of the queue for the rest of its time, so one message is ever up at a time.
        /// </summary>
        void PauseToast() {
            if (!toast.isVisible || Time.unscaledTime >= toastUntil) return;
            float left = toastUntil - Time.unscaledTime;
            if (left >= toastMinSeconds) {
                var rest = toastQueue.ToArray();
                toastQueue.Clear();
                toastQueue.Enqueue((toastLabel.text, toastIcon.sprite, toastIcon.color, null, left, toastEvent));
                foreach (var entry in rest) if (toastQueue.Count < ToastQueueLimit) toastQueue.Enqueue(entry);
            }
            HideToast();
        }

        /// <summary>Takes the toast down now (its queue is left alone).</summary>
        void HideToast() {
            toastUntil = Time.unscaledTime;
            Show(toast, false, 0f);
        }

        void ShowToast(string message, Sprite icon, Color iconColor, SfxSound sound, float seconds, HS_RoundEvent during) {
            toastEvent = during;
            toastShownAt = Time.unscaledTime;
            FitToastText(message);
            toastLabel.text = message;
            toastIcon.sprite = icon != null ? icon : infoIcon;
            toastIcon.color = iconColor;
            toastUntil = Time.unscaledTime + seconds;
            Show(toast, true);
            if (sound != null) GameSfx.Play(sound);
        }
    }
}
