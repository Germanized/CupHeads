using System.IO;
using UnityEngine;
using UnityEngine.UI;
using CupheadOnline.Diagnostics;
using CupheadOnline.Patches;

namespace CupheadOnline.UI
{
    // Owned by the slot screen. UpdateMainMenu supplies a heartbeat only on
    // frames where the menu is actually handling input (including the lobby).
    internal sealed class MenuPointer : MonoBehaviour
    {
        const int None = int.MinValue;
        const int Creator = -2;
        const int Back = -3;
        GameObject _surface;
        RectTransform _pill, _hand;
        Image _badge;
        Sprite _circle, _gradient, _portrait, _glove;
        Text[] _items;
        int _frame = -1, _pressed = None, _acceptFrame = -1;
        bool _ownsCursor, _usingMouse, _hover, _main, _moved, _down, _up;
        CursorLockMode _savedLock;
        bool _savedVisible;
        Vector2 _position;
        RectTransform _tourTarget;
        int _tourPress;

        internal void TourClickCreator() => TourClick(_pill);
        internal void TourClickLobby() => TourClick(_items[MpMenuState.MainMenuMpIndex].rectTransform);
        internal void TourClick(RectTransform target)
        {
            if (!UiTour.Active || target == null) return;
            _tourTarget = target;
            _tourPress = 2;
        }

        internal bool Accept => _acceptFrame == Time.frameCount;
        internal Vector2 Position => _position;
        internal int Wheel { get; private set; }
        internal bool BackDown => _usingMouse && Input.GetMouseButtonDown(1);
        internal bool HasPointerInput => _usingMouse && (_moved || _down || _up || Wheel != 0);
        internal bool TourHover { get; set; }

        internal void Build(Text[] items, GameObject credits)
        {
            _items = items;
            _position = Input.mousePosition;
            _surface = new GameObject("CupHeads Menu Pointer");
            var canvas = _surface.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 245;
            var scaler = _surface.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;
            _surface.SetActive(false);

            if (Plugin.ShowCreditsMenu)
            {
                _circle = Capsule(96, 96, false);
                _gradient = Capsule(540, 132, true);
                _portrait = ReadPortrait();
                _badge = NativeUiKit.MakeImage(_surface, "Creator", _gradient, Vector2.zero, new Vector2(270, 66));
                _pill = _badge.rectTransform;
                _pill.anchorMin = _pill.anchorMax = Vector2.one;
                _pill.anchoredPosition = new Vector2(-173, -66);
                MakeAvatar(_badge.gameObject, new Vector2(-101, 0), 54);
                NativeUiKit.MakeText(_badge.gameObject, "Name", FontRole.Memphis, 30, Color.white,
                    TextAnchor.MiddleCenter, new Vector2(30, 0), new Vector2(197, 53)).text = "Germanized";
                MakeAvatar(credits, new Vector2(0, 130), 80);
            }
            _glove = Glove();
            _hand = NativeUiKit.MakeImage(_surface, "Pointer", _glove, Vector2.zero, new Vector2(48, 48)).rectTransform;
            _hand.pivot = new Vector2(.33f, .95f);
        }

        void MakeAvatar(GameObject parent, Vector2 position, float size)
        {
            if (_portrait == null) return;
            var border = NativeUiKit.MakeImage(parent, "Avatar border", _circle, position, Vector2.one * size);
            var crop = NativeUiKit.MakeImage(border.gameObject, "Crop", _circle, Vector2.zero, Vector2.one * (size - 4));
            crop.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            NativeUiKit.MakeImage(crop.gameObject, "Germanized", _portrait, Vector2.zero, Vector2.one * (size - 4));
        }

        internal void Tick(bool main)
        {
            _main = main;
            _hover = false;
            if (_frame != Time.frameCount - 1 || _up) _pressed = None;
            _frame = Time.frameCount;
            var point = (Vector2)Input.mousePosition;
            _down = Input.GetMouseButtonDown(0);
            _up = Input.GetMouseButtonUp(0);
            float scroll = Input.mouseScrollDelta.y;
            Wheel = scroll < 0f ? 1 : scroll > 0f ? -1 : 0;
            _moved = (point - _position).sqrMagnitude >= 2f;
            if (_moved || _down || _up || Wheel != 0 || Input.GetMouseButtonDown(1)) _usingMouse = true;
            if (Input.anyKeyDown && !_down && !Input.GetMouseButtonDown(1)) _usingMouse = false;
            if (!Application.isFocused || point.x < 0 || point.x >= Screen.width ||
                point.y < 0 || point.y >= Screen.height || InterruptingPrompt.IsInterrupting() ||
                ShortcutsCard.Visible || UiTour.AnyActive)
                _usingMouse = false;
            _position = point;
            // Drive real hit testing during the background tour. Never move
            // the system mouse or synthesize OS events.
            if (UiTour.Active && TourHover && _pill != null)
            {
                _position = (Vector2)_pill.position + new Vector2(40, 12);
                _usingMouse = true;
                _down = _up = false;
            }
            else if (UiTour.Active && _tourTarget != null)
            {
                _position = RectTransformUtility.WorldToScreenPoint(UiCamera(_tourTarget),
                    _tourTarget.TransformPoint(_tourTarget.rect.center));
                _down = _tourPress == 2;
                _up = _tourPress == 1;
                _usingMouse = true;
                if (--_tourPress <= 0) _tourTarget = null;
            }
            if (!_usingMouse || _down) _pressed = None;
        }

        internal bool Click(int key)
        {
            if (!_usingMouse) return false;
            if (_down) _pressed = key;
            return _up && _pressed == key;
        }

        internal bool ClickBack(RectTransform rect)
        {
            return BackDown || (HasPointerInput && Hit(rect, _position) && Click(Back));
        }

        // Hover only on movement, so a parked mouse never undoes D-pad navigation.
        internal bool MainMenu(SlotSelectScreen screen)
        {
            if (!_usingMouse) return false;
            _hover = _pill != null && !ConnectionHUD.Visible && Hit(_pill, _position);
            if (_hover) return Click(Creator);
            if (!HasPointerInput || MpMenuState.SelectionField == null) return false;
            for (int i = 0; i < _items.Length; i++)
            {
                Text item = _items[i];
                if (UiTour.Active && i != MpMenuState.MainMenuMpIndex) continue;
                if (item == null || !HitLabel(item, _position)) continue;
                MpMenuState.SelectionField.SetValue(screen, i);
                if (Click(i)) _acceptFrame = Time.frameCount;
                break;
            }
            return false;
        }

        static Camera UiCamera(RectTransform rect)
        {
            var canvas = rect.GetComponentInParent<Canvas>();
            return canvas == null || canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null : canvas.rootCanvas.worldCamera ?? Camera.main;
        }

        internal static bool Hit(RectTransform rect, Vector2 screen)
        {
            return rect != null && rect.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(rect, screen, UiCamera(rect));
        }

        static bool HitLabel(Text text, Vector2 screen)
        {
            RectTransform rect = text.rectTransform;
            if (!rect.gameObject.activeInHierarchy || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                rect, screen, UiCamera(rect), out Vector2 point)) return false;
            var bounds = rect.rect;
            float width = text.preferredWidth;
            float x = bounds.center.x;
            switch ((int)text.alignment % 3)
            {
                case 0: x = bounds.xMin + width * .5f; break;
                case 2: x = bounds.xMax - width * .5f; break;
            }
            return Mathf.Abs(point.x - x) <= width * .5f + 12 &&
                Mathf.Abs(point.y - bounds.center.y) <= Mathf.Min(bounds.height * .5f, text.fontSize * .57f);
        }

        void LateUpdate()
        {
            if (_surface == null || _hand == null) return;
            bool active = _frame == Time.frameCount && !ShortcutsCard.Visible;
            bool cursor = active && _usingMouse;
            bool show = active && _main && !ConnectionHUD.Visible && !MpMenuState.InMpMenu && !CreditsState.InCredits;
            if (_surface.activeSelf != (show || cursor)) _surface.SetActive(show || cursor);
            if (_pill != null)
            {
                if (_pill.gameObject.activeSelf != show) _pill.gameObject.SetActive(show);
                float scale = _hover ? _pressed == Creator && !_up ? .97f : 1.045f : 1;
                _pill.localScale = Vector3.Lerp(_pill.localScale, Vector3.one * scale, Time.unscaledDeltaTime * 20);
                _badge.color = _hover ? Color.white : new Color(.94f, .94f, .98f, .96f);
            }
            if (_hand.gameObject.activeSelf != cursor) _hand.gameObject.SetActive(cursor);
            if (!cursor) { Restore(); return; }
            if (!_ownsCursor && !UiTour.Active)
            {
                _savedLock = Cursor.lockState;
                _savedVisible = Cursor.visible;
                _ownsCursor = true;
                if (_savedLock != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
            }
            // Cuphead.Update writes Cursor.visible every frame.
            if (_ownsCursor) Cursor.visible = false;
            _hand.position = _position;
            _hand.localScale = Vector3.one * (Input.GetMouseButton(0) ? .88f : 1f);
        }

        void Restore()
        {
            if (!_ownsCursor) return;
            Cursor.visible = _savedVisible;
            if (_savedLock != CursorLockMode.None) Cursor.lockState = _savedLock;
            _ownsCursor = false;
        }

        void OnDisable()
        {
            Restore();
            if (_surface != null) _surface.SetActive(false);
        }

        void OnDestroy()
        {
            if (_surface != null) Destroy(_surface);
            foreach (var sprite in new[] { _circle, _gradient, _portrait, _glove })
            {
                if (sprite == null) continue;
                Destroy(sprite.texture);
                Destroy(sprite);
            }
        }

        static Sprite ReadPortrait()
        {
            using (var stream = typeof(MenuPointer).Assembly.GetManifestResourceStream("CupheadOnline.Germanized.png"))
            {
                if (stream == null) return null;
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                using (var reader = new BinaryReader(stream))
                {
                    if (ImageConversion.LoadImage(texture, reader.ReadBytes((int)stream.Length), true))
                        return SpriteFor(texture);
                }
                Destroy(texture);
                return null;
            }
        }

        static Sprite SpriteFor(Texture2D texture)
        {
            texture.wrapMode = TextureWrapMode.Clamp;
            return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one * .5f,
                100f, 0, SpriteMeshType.FullRect);
        }

        static Sprite Capsule(int width, int height, bool gradient)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixels = new Color32[width * height];
            float r = height * .5f;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float dx = Mathf.Max(0, Mathf.Abs(x + .5f - width * .5f) - (width * .5f - r));
                float dy = y + .5f - r;
                float edge = r - Mathf.Sqrt(dx * dx + dy * dy);
                Color c = Color.white;
                if (gradient)
                {
                    float t = (x + height - y) / (float)(width + height);
                    c = Color.Lerp(new Color(.80f,.10f,.38f), new Color(.10f,.38f,.79f), t);
                    c = Color.Lerp(c, Color.white, .42f * Mathf.Clamp01(2 - edge));
                }
                c.a = Mathf.Clamp01(edge + .5f);
                pixels[y * width + x] = c;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return SpriteFor(texture);
        }

        // A small inked glove, with the fingertip as the click point.
        static Sprite Glove()
        {
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            var pixels = new Color32[64 * 64];
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float d = Mathf.Min(Distance(x, y, 21, 10, 32, 7), Distance(x, y, 34, 24, 38, 7));
                d = Mathf.Min(d, Distance(x, y, 46, 29, 39, 7));
                d = Mathf.Min(d, Distance(x, y, 54, 34, 39, 6));
                d = Mathf.Min(d, Distance(x, y, 35, 37, 37, 20));
                float thumb = Mathf.Clamp((x + y - 42) * .5f, 0, 12);
                d = Mathf.Min(d, new Vector2(x-10-thumb, y-32-thumb).magnitude - 7);
                float cuff = Mathf.Max(Mathf.Abs(x-35)-16, Mathf.Abs(y-56)-5);
                Color ink = new Color(.09f,.06f,.07f);
                Color color = d > -3 ? ink : new Color(1,.95f,.82f);
                if (cuff <= 0) color = cuff > -2 ? ink : new Color(.91f,.20f,.14f);
                color.a = Mathf.Clamp01(.5f - Mathf.Min(cuff,d));
                pixels[(63-y)*64+x] = color;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return SpriteFor(texture);
        }

        static float Distance(int x, int y, float cx, float lo, float hi, float radius)
        {
            return new Vector2(x - cx, y - Mathf.Clamp(y, lo, hi)).magnitude - radius;
        }
    }
}
