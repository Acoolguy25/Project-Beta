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
    /// <summary>HUD controller, results: the survivors' reveal, the results card and the round recap.</summary>
    public sealed partial class HS_ClientController {
        /// <summary>
        /// Fills the results card from your side's view, and returns whether you won. The badge wears the winning
        /// side's team colour (hider green, seeker red, as everywhere else); the line under the headline says what
        /// it means for you in your win or loss colour. A seeker whose win does not count (they joined late, or
        /// left and came back) is told so instead.
        /// </summary>
        bool ShowResultsBanner(HS_Role me) {
            bool hidersWin = state.hidersLeft > 0;
            bool recapNow = recapRound == state.round && recap.played;
            bool mySideWon = me switch { HS_Role.None => hidersWin, HS_Role.Caught => false, _ => hidersWin == (me == HS_Role.Hider) };
            bool winDenied = mySideWon && recapNow && !recap.won && me != HS_Role.None;
            if (winDenied) mySideWon = false;
            Color team = hidersWin ? Theme.success : Theme.danger;
            bannerTitle.text = hidersWin ? "HIDERS WIN" : "SEEKERS WIN";
            bannerIcon.sprite = hidersWin ? hiderIcon : seekerIcon;
            bannerIcon.color = GlyphOn(team);
            bannerBadge.color = new Color(team.r, team.g, team.b, bannerBadge.color.a);
            string outcome = Outcome(me, hidersWin, winDenied);
            bannerOutcome.text = outcome;
            // The badge carries the team colour; the line stays neutral (red reads as a loss everywhere else):
            // bright for a win, muted otherwise. One accent per card.
            bannerOutcome.color = mySideWon ? Theme.textPrimary : Theme.textSecondary;
            bannerOutcome.gameObject.SetActive(outcome.Length > 0);
            bannerSubtitle.text = ResultsCount(me, hidersWin);
            return mySideWon;
        }

        /// <summary>
        /// The card's third line: the count ("1 of 2 stayed hidden", "2 of 2 found"), or for a seeker who tagged
        /// someone, who they got: the line under "You found them all" adds something rather than repeat it.
        /// </summary>
        string ResultsCount(HS_Role me, bool hidersWin) {
            int atStart = Mathf.Max(state.hidersAtStart, state.hidersLeft);
            if (Seeks(me) && myTags.Count > 0)
                return myTags.Count == 1 ? $"You tagged {myTags[0]}" : $"You tagged {myTags.Count} hiders";
            return hidersWin ? $"{state.hidersLeft} of {atStart} stayed hidden" : $"{atStart} of {atStart} found";
        }

        /// <summary>The results card's line for you: "You survived", "You found them all", "They got away"...</summary>
        static string Outcome(HS_Role me, bool hidersWin, bool winDenied) => me switch {
            _ when winDenied => "Joined late: no win this time",
            HS_Role.Hider => "You survived",
            HS_Role.Caught => "You were found",
            HS_Role.Seeker => hidersWin ? "They got away" : "You found them all",
            _ => "",
        };

        void OnReveal(HS_RevealBroadcast message, Channel channel) {
            spots = message.spots ?? System.Array.Empty<HS_HidingSpot>();
            spotsRound = message.round;
            StopBeacons();
            // Names stay up for the whole results phase and draw over the world, so everyone can see
            // where the survivors were from where they stand. Your own spot needs no label.
            float seconds = Mathf.Max(1f, message.seconds);
            for (int i = 0; i < spots.Length; i++) {
                HS_HidingSpot spot = spots[i];
                beacons.Add(GameFx.Start(FxKind.BeaconBeam, spot.position, Theme.success, revealBeaconScale));
                if (spot.clientId != MyId)
                    FloatingText.Callout(spot.position + Vector3.up * (revealLabelHeight + RevealStack(i) * revealLabelStep), spot.name, Theme.success, revealLabelSize, seconds);
            }
            RefreshSpots();
        }

        /// <summary>
        /// How many labelled survivors before <paramref name="index"/> hid close by, so names of survivors who
        /// stood together stack instead of printing over each other.
        /// </summary>
        int RevealStack(int index) {
            int stack = 0;
            for (int j = 0; j < index; j++)
                if (spots[j].clientId != MyId && (spots[j].position - spots[index].position).sqrMagnitude < revealLabelSpacing * revealLabelSpacing) stack++;
            return stack;
        }

        /// <summary>Fills the banner's "who hid where" list from the latest reveal.</summary>
        void RefreshSpots() {
            if (bannerSpots == null) return;
            if (spots.Length == 0 || spotsRound != state.round) { SetBannerRow(bannerSpots, ""); return; }
            var text = new StringBuilder();
            string hex = UITheme.ToRichTextHex(Theme.textPrimary), muted = UITheme.ToRichTextHex(Theme.textMuted);
            int shown = Mathf.Min(spots.Length, bannerSpotLines);
            for (int i = 0; i < shown; i++) {
                string area = SpotName(spots[i].position);
                if (i > 0) text.Append('\n');
                if (spots[i].clientId == MyId) {
                    // Your own line speaks to you: "You hid in the Foyer".
                    text.Append(area.Length > 0 ? $"You hid in the {area}" : "You stayed hidden");
                    continue;
                }
                text.Append("<color=#").Append(hex).Append('>').Append(spots[i].name).Append("</color>");
                if (area.Length > 0) text.Append(" <color=#").Append(muted).Append(">·</color> ").Append(area);
            }
            if (spots.Length > shown) text.Append($"\n+{spots.Length - shown} more");
            SetBannerRow(bannerSpots, text.ToString());
        }

        /// <summary>Sets a results card row; an empty row is switched off, so the card closes up around it.</summary>
        static void SetBannerRow(TMP_Text row, string text) {
            row.text = text;
            row.gameObject.SetActive(text.Length > 0);
        }

        /// <summary>Where a survivor hid, as precisely as the map knows: a closet by name, else the room.</summary>
        string SpotName(Vector3 position) {
            if (map == null) return "";
            HS_HideDoor door = map.Door(map.DoorAround(position));
            return door != null && !string.IsNullOrEmpty(door.spotName) ? door.spotName : map.AreaAt(position);
        }

        void OnRecap(HS_RoundRecapBroadcast message, Channel channel) {
            recap = message;
            recapRound = message.round;
            RefreshRecap();
            // The recap can land after the results state: re-colour the card from your own result.
            if (hasState && state.phase == HS_Phase.Results && recapRound == state.round) ShowResultsBanner(MyRole);
            if (!message.played) return;
            if (message.newBest || message.winStreak >= 2) GameSfx.Play(recordSound);
            if (message.newBest && TryCelebrationPoint(out Vector3 point)) GameFx.Play(FxKind.Confetti, point, Theme.warning, celebrationScale);
        }

        /// <summary>
        /// Fills the results card's MVP line from the latest recap. Your own points, record and streak are on the
        /// match summary card beside it, so the results card does not repeat them.
        /// </summary>
        void RefreshRecap() {
            if (bannerMvp == null) return;
            if (recapRound != state.round || recap.mvpClientId < 0 || string.IsNullOrEmpty(recap.mvpName)) {
                SetBannerRow(bannerMvp, "");
                return;
            }
            // "MVP  Sam · 70 pts": the label in the secondary colour, then the name, and the dot between name and score.
            string label = UITheme.ToRichTextHex(Theme.textSecondary);
            string who = recap.mvpClientId == MyId ? "You" : recap.mvpName;
            SetBannerRow(bannerMvp, $"<color=#{label}><b>MVP</b></color>  {who}{Separator}<color=#{UITheme.ToRichTextHex(Theme.textMuted)}>{recap.mvpPoints} pts</color>");
        }
    }
}
