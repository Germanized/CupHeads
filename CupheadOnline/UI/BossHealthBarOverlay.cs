using CupheadOnline.Sync;
using UnityEngine;
using UnityEngine.UI;

namespace CupheadOnline.UI
{
    /// <summary>
    /// One strip for the whole battle. The level's own death-screen timeline
    /// already aggregates separate enemies, skipped phases and scripted damage.
    /// </summary>
    public static class BossHealthBarOverlay
    {
        const float Width = 568f;
        const float TrackWidth = Width - 60f;

        static GameObject _canvas;
        static RectTransform _fill, _trail, _track;
        static Text _value;
        static Level.Timeline _timeline;
        static int _markers, _current, _total;
        static float _lastRatio;

        public static void Tick()
        {
            var level = Level.Current;
            if (!Plugin.ShowBossHealthBars || level == null || level.LevelType != Level.Type.Battle
                || level.Ending || SceneLoader.CurrentlyLoading)
            {
                Hide();
                return;
            }

            var timeline = level.timeline;
            float current, total;
            if (timeline != null && timeline.health > 0f)
            {
                total = timeline.health;
                if (MultiplayerSession.IsClient && EnemySyncManager.HostTimelineTotal > 0)
                    total = EnemySyncManager.HostTimelineTotal;
                else if (BossHealthScaler.IsActive)
                    total *= BossHealthScaler.CurrentMultiplier;
                current = Mathf.Clamp(total - timeline.damage, 0f, total);
            }
            else if (!EnemySyncManager.TryGetBossRange(out current, out total))
            {
                Hide();
                return;
            }

            int markers = timeline != null && timeline.events != null ? timeline.events.Count : 0;
            if (_canvas == null || timeline != _timeline || markers != _markers)
                Create(timeline, markers);

            int hp = Mathf.CeilToInt(current);
            int max = Mathf.CeilToInt(total);
            if (hp != _current || max != _total)
            {
                _current = hp;
                _total = max;
                _value.text = hp + " / " + max;
            }

            float ratio = Mathf.Clamp01(current / total);
            if (ratio != _lastRatio)
            {
                _lastRatio = ratio;
                _fill.localScale = new Vector3(ratio, 1f, 1f);
            }
            float lag = _trail.localScale.x;
            if (lag != ratio)
                _trail.localScale = new Vector3(Mathf.MoveTowards(Mathf.Max(lag, ratio), ratio,
                    Time.unscaledDeltaTime * 0.55f), 1f, 1f);
        }

        static RectTransform MakeFill(string name, Color color)
        {
            var image = NativeUiKit.MakeImage(_track.gameObject, name, null, Vector2.zero,
                new Vector2(TrackWidth - 6f, 12f));
            image.color = color;
            var rt = image.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(3f, 0f);
            rt.localScale = new Vector3(0f, 1f, 1f);
            return rt;
        }

        static void Create(Level.Timeline timeline, int markers)
        {
            Hide();
            _timeline = timeline;
            _markers = markers;
            _lastRatio = _current = _total = -1;
            _canvas = NativeUiKit.MakeOverlayCanvas("CupHeads_Fight", 141);
            var card = NativeUiKit.MakeCard(_canvas, "Fight", Vector2.zero, new Vector2(Width, 92f), false, null);
            NativeUiKit.TopAnchor(card.rectTransform, 0f, 24f);
            var title = NativeUiKit.MakeText(card.gameObject, "Title", FontRole.Vogue, 23, NativeUiKit.Ink,
                TextAnchor.MiddleLeft, new Vector2(-130f, 14f), new Vector2(248f, 30f));
            title.text = "BOSS HP";
            _value = NativeUiKit.MakeText(card.gameObject, "Health", FontRole.Memphis, 21, NativeUiKit.Ink,
                TextAnchor.MiddleRight, new Vector2(130f, 14f), new Vector2(248f, 30f));

            var track = NativeUiKit.MakeImage(card.gameObject, "Track", null,
                new Vector2(0f, -13f), new Vector2(TrackWidth, 18f));
            track.color = NativeUiKit.Ink;
            _track = track.rectTransform;
            _trail = MakeFill("Recent damage", new Color(1f, 0.77f, 0.22f));
            _fill = MakeFill("Health", NativeUiKit.Red);
            for (int i = 0; i < markers; i++)
            {
                float fraction = timeline.events[i].percentage;
                if (fraction <= 0f || fraction >= 1f) continue;
                float x = (0.5f - fraction) * (TrackWidth - 6f);
                var tick = NativeUiKit.MakeImage(track.gameObject, "Phase", null,
                    new Vector2(x, 0f), new Vector2(3f, 18f));
                tick.color = NativeUiKit.Ink;
            }
        }

        public static void Reset() => Hide();

        public static void Hide()
        {
            if (_canvas != null) Object.Destroy(_canvas);
            _canvas = null;
            _timeline = null;
            _fill = _trail = _track = null;
            _value = null;
        }
    }
}
