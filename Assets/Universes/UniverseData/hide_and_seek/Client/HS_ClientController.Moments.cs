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
    /// <summary>HUD controller, round moments: tags, the last hider, pings, server answers and taunts.</summary>
    public sealed partial class HS_ClientController {
        void OnTag(HS_TagBroadcast message, Channel channel) {
            roles[message.hiderId] = HS_Role.Caught;
            // Look again now: the tag prompt must not stay on a hider who was just found.
            nextHiderScan = 0f;
            bool tagged = message.hiderId == MyId, tagger = message.seekerId == MyId;
            // The two players involved get a toast; the feed line is for everyone else.
            if (!tagged && !tagger) AddFeed($"<color=#{UITheme.ToRichTextHex(Theme.danger)}>{message.seekerName}</color> found <color=#{UITheme.ToRichTextHex(Theme.success)}>{message.hiderName}</color>", tagIcon);
            if (tagged) Toast("Found: now you seek", caughtIcon, null, ToastLong);
            else if (tagger) {
                myTags.Add(message.hiderName);
                // The round's last tag is the seeker's win: the same headline card as GO, not a passing toast.
                if (message.hidersLeft == 0) ShowAlert("TAGGED", Theme.danger, finalTagAlertSeconds, tagIcon, $"{message.hiderName} · last hider");
                else Toast($"Got {message.hiderName}", tagIcon, null, ToastShort);
            }
            if (tagged) RefreshRoleCard(MyRole);
            PlayTagMoment(message.hiderId, tagged, tagger);
        }

        /// <summary>Sting, a poof of smoke where the hider was, a flash and a slow shake for whoever was involved.</summary>
        void PlayTagMoment(int hiderId, bool tagged, bool tagger) {
            LocalCharacter hider = CharacterLookup.ByClientId(hiderId);
            if (tagged || tagger) {
                GameSfx.Play(tagSting);
                ScreenFx.Flash(tagged ? taggedFlash : taggerFlash, flashSeconds);
                CameraShake.Kick(tagged ? tagShake : tagShake * taggerShakeFactor, tagShakeSeconds);
            }
            if (hider == null) return;
            Vector3 feet = hider.transform.position;
            if (!tagged && !tagger) {
                GameSfx.PlayAt(tagSting, feet);
                CameraShake.Explosion(feet, tagShakeRadius, tagShake * bystanderShakeFactor, tagShakeSeconds);
            }
            // Layered puffs from feet to head swallow the robot (one stretched puff showed hard edges).
            for (int i = 0; i < poofPasses; i++) GameFx.Poof(feet, poofHeight, poofTint, poofScale * PoofDistanceFactor(feet));
            HitFlash.On(hider, Color.white);
        }

        /// <summary>1 at <see cref="poofFullSizeDistance"/> or further from the camera, easing to <see cref="poofNearFactor"/> up close.</summary>
        float PoofDistanceFactor(Vector3 feet) {
            var cam = Camera.main;
            if (cam == null) return 1f;
            float near = Mathf.Clamp01(Vector3.Distance(cam.transform.position, feet) / poofFullSizeDistance);
            return Mathf.Lerp(poofNearFactor, 1f, near);
        }

        void AnnounceLastHider(HS_Role me) {
            if (state.phase != HS_Phase.Seeking) return;
            GameSfx.Play(lastHiderSting);
            GameSfx.Play(lastHiderVoice);
            if (me == HS_Role.Hider) ShowAlert("LAST ONE", Theme.danger, lastHiderTextSeconds, hiderIcon, "Every seeker is on you");
            else ShowAlert("LAST HIDER", Theme.danger, lastHiderTextSeconds, seekerIcon, "One left to find");
            string name = roles.Where(r => r.Value == HS_Role.Hider).Select(r => CharacterLookup.ByClientId(r.Key)).FirstOrDefault(c => c != null)?.DisplayName;
            AddFeed(name != null ? $"Last: <color=#{UITheme.ToRichTextHex(Theme.success)}>{name}</color>" : "1 left", hiderIcon);
        }

        void OnPing(HS_PingBroadcast message, Channel channel) {
            ClearPings();
            if (map == null || map.pingPrefab == null || message.positions == null) return;
            foreach (var p in message.positions)
                pings.Add((Instantiate(map.pingPrefab, p, Quaternion.identity, map.transform), Time.unscaledTime + pingSeconds));
            Toast("Hiders pinged", pingIcon, pingSound, ToastLong, iconColor: Theme.danger);
        }

        void OnResult(HS_ResultBroadcast message, Channel channel) {
            // Ability messages (a refusal, a radar warning) go on the line above the bar, clear of the view.
            if (message.ability != HS_Ability.None && abilityBar != null && abilityBar.Visible) {
                abilityBar.Say(message.message, ToastMedium);
                if (message.accepted) GameSfx.Play(pingSound);
                return;
            }
            // An accepted message to a hider is a ping on them: red, so it never reads as an event's advice.
            Toast(message.message, message.accepted ? pingIcon : infoIcon, message.accepted ? pingSound : null, ToastMedium,
                iconColor: message.accepted ? Theme.danger : (Color?)null);
        }

        void OnTaunt(HS_TauntBroadcast message, Channel channel) {
            if (message.clientId != MyId) {
                // The taunter's own sound from the shop, and its colour on the ring and the "!" (the Classic is the theme's amber).
                HS_TauntInfo taunt = HS_Cosmetics.TauntOrClassic(message.tauntId);
                Color mark = taunt.Id == HS_Cosmetics.ClassicTaunt ? Theme.warning : taunt.Color;
                GameSfx.PlayAt(TauntSoundOf(taunt.Id), message.position);
                // Seekers (and other hiders) also see where it came from, if they are looking that way.
                GameFx.Play(FxKind.ShockwaveRing, message.position, mark, tauntRingScale);
                FloatingText.Callout(message.position + Vector3.up * tauntMarkHeight, "!", mark, 1f, tauntMarkSeconds);
                return;
            }
            tauntsUsed = message.used;
            tauntPendingUntil = 0f;
            if (message.correction) return;
            GameSfx.Play(TauntSoundOf(message.tauntId));
            lastTauntAt = Time.unscaledTime;
            // The XP shows on the HUD popup by the points chip (a label over your own head is out of view in first person).
            ShowPointsPopup(message.brave ? $"+{message.xp} Brave" : $"+{message.xp} Taunt");
            if (message.brave) Toast("Brave taunt", tauntIcon, null, ToastShort); // the popup carries the XP
        }

        /// <summary>The sound of a shop taunt, or the Classic one for an empty or unknown id.</summary>
        SfxSound TauntSoundOf(string tauntId) {
            if (!string.IsNullOrEmpty(tauntId))
                foreach (HS_TauntSound entry in tauntSounds)
                    if (entry.id == tauntId && entry.sound != null) return entry.sound;
            return tauntSound;
        }
    }
}
