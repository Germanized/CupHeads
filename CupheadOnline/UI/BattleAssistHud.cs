using CupheadOnline.Sync;
using UnityEngine;
using UnityEngine.UI;

namespace CupheadOnline.UI
{
    public static class BattleAssistHud
    {
        static GameObject _canvas;
        static Text _clock, _score, _scaling;
        static Levels? _battle;
        static Level _attempt;
        static int _deaths, _parries, _retries;
        static int _seconds;
        static float _multiplier;
        static bool _dirty;

        static bool TrackBattle()
        {
            var level = Level.Current;
            if (level == null || level.LevelType != Level.Type.Battle)
                return false;

            if (_battle != level.CurrentLevel)
            {
                Reset();
                _battle = level.CurrentLevel;
            }
            else if (_attempt != level)
            {
                // Count the new attempt once it actually loads. A guest may
                // request Retry twice, or follow a host retry without requesting it.
                _retries++;
                _dirty = true;
            }
            _attempt = level;
            return true;
        }

        public static void Tick()
        {
            if (SceneLoader.CurrentlyLoading)
                return;
            if (!TrackBattle())
            {
                if (_battle.HasValue) Reset();
                return;
            }
            if (!Plugin.ShowBattleAssistHud)
            {
                Hide();
                return;
            }

            if (_canvas == null) Create();
            int seconds = Mathf.Max(0, Mathf.FloorToInt(_attempt.LevelTime));
            if (seconds != _seconds)
            {
                _seconds = seconds;
                _clock.text = (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");
            }
            if (_dirty)
            {
                _dirty = false;
                _score.text = "Deaths " + _deaths + "    Parries " + _parries + "    Retries " + _retries;
            }

            float multiplier = Plugin.BossHpScalingEnabled ? BossHealthScaler.CurrentMultiplier : 1f;
            if (multiplier != _multiplier)
            {
                _multiplier = multiplier;
                _scaling.text = multiplier > 1.0001f ? "HP x" + multiplier.ToString("0.00") : "";
            }
        }

        static bool IsLocal(AbstractPlayerController player)
        {
            return player != null && player.id == (MultiplayerSession.IsActive ? MultiplayerSession.LocalId : PlayerId.PlayerOne);
        }

        public static void RecordLocalDeath(AbstractPlayerController player)
        {
            if (!IsLocal(player) || !TrackBattle()) return;
            _deaths++;
            _dirty = true;
        }

        public static void RecordLocalParry(AbstractPlayerController player)
        {
            if (!IsLocal(player) || !TrackBattle()) return;
            _parries++;
            _dirty = true;
        }

        static void Create()
        {
            _canvas = NativeUiKit.MakeOverlayCanvas("CupHeads_BattleAssist", 142);
            var card = NativeUiKit.MakeCard(_canvas, "Score", Vector2.zero, new Vector2(360f, 100f), false, null);
            var rt = card.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(28f, -24f);
            _clock = NativeUiKit.MakeText(card.gameObject, "Time", FontRole.Vogue, 28, NativeUiKit.Red,
                TextAnchor.MiddleLeft, new Vector2(-80f, 15f), new Vector2(144f, 34f));
            _scaling = NativeUiKit.MakeText(card.gameObject, "Scale", FontRole.Memphis, 19, NativeUiKit.InkSoft,
                TextAnchor.MiddleRight, new Vector2(80f, 15f), new Vector2(144f, 30f));
            _score = NativeUiKit.MakeText(card.gameObject, "Totals", FontRole.Memphis, 18, NativeUiKit.Ink,
                TextAnchor.MiddleLeft, new Vector2(0f, -15f), new Vector2(304f, 26f));
            _score.resizeTextForBestFit = true;
            _score.resizeTextMinSize = 13;
            _score.resizeTextMaxSize = 18;
            _dirty = true;
            _seconds = -1;
            _multiplier = -1f;
        }

        public static void Hide()
        {
            if (_canvas != null) Object.Destroy(_canvas);
            _canvas = null;
            _clock = _score = _scaling = null;
        }

        public static void Reset()
        {
            _attempt = null;
            _battle = null;
            _deaths = _parries = _retries = 0;
            Hide();
        }
    }
}
