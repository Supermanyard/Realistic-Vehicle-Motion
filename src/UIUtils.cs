// ---------------------------------------------------------------------------
// Derived from Advanced Vehicle Options (AVO).
//   Original work Copyright (C) SamsamTS and the AVO contributors.
//   AVO is licensed under the GNU General Public License version 2.
// This file was substantially modified by Ra6mt for
//   Realistic Vehicle Motion (RVM) during 2026 (versions 1.0.x - 1.2.0).
// RVM as a whole is distributed under the GNU GPL v2; see LICENSE.
// ---------------------------------------------------------------------------
using System.Collections.Generic;

using UnityEngine;
using ColossalFramework.UI;

namespace SmoothTurn
{
    public class UIUtils
    {
        // Figuring all this was a pain (no documentation whatsoever)
        // So if your are using it for your mod consider thanking me (SamsamTS)
        // Extended Public Transport UI's code helped me a lot so thanks a lot AcidFire

        public static UIButton CreateButton(UIComponent parent)
        {
            UIButton button = (UIButton)parent.AddUIComponent<UIButton>();

            button.atlas = GetAtlas("Ingame");
            button.size = new Vector2(90f, 30f);
            button.textScale = 0.8f;
            button.normalBgSprite = "ButtonMenu";
            button.hoveredBgSprite = "ButtonMenuHovered";
            button.pressedBgSprite = "ButtonMenuPressed";
            button.canFocus = false;

            return button;
        }

        public static UICheckBox CreateCheckBox(UIComponent parent)
        {
            UICheckBox checkBox = (UICheckBox)parent.AddUIComponent<UICheckBox>();

            checkBox.width = 300f;
            checkBox.height = 20f;
            checkBox.clipChildren = true;

            UISprite sprite = checkBox.AddUIComponent<UISprite>();
            sprite.atlas = GetAtlas("Ingame");
            sprite.spriteName = "ToggleBase";
            sprite.size = new Vector2(16f, 16f);
            sprite.relativePosition = Vector3.zero;

            checkBox.checkedBoxObject = sprite.AddUIComponent<UISprite>();
            ((UISprite)checkBox.checkedBoxObject).atlas = GetAtlas("Ingame");
            ((UISprite)checkBox.checkedBoxObject).spriteName = "ToggleBaseFocused";
            checkBox.checkedBoxObject.size = new Vector2(16f, 16f);
            checkBox.checkedBoxObject.relativePosition = Vector3.zero;

            checkBox.label = checkBox.AddUIComponent<UILabel>();
            checkBox.label.text = " ";
            checkBox.label.textScale = 0.8f;
            checkBox.label.relativePosition = new Vector3(22f, 2f);

            return checkBox;
        }

        public static UITextField CreateTextField(UIComponent parent)
        {
            UITextField textField = parent.AddUIComponent<UITextField>();

            textField.atlas = GetAtlas("Ingame");
            textField.size = new Vector2(90f, 20f);
            textField.padding = new RectOffset(6, 6, 3, 3);
            textField.builtinKeyNavigation = true;
            textField.isInteractive = true;
            textField.readOnly = false;
            textField.horizontalAlignment = UIHorizontalAlignment.Center;
            textField.selectionSprite = "EmptySprite";
            textField.selectionBackgroundColor = new Color32(0, 172, 234, 255);
            textField.normalBgSprite = "TextFieldPanelHovered";
            textField.disabledBgSprite = "TextFieldPanelHovered";
            textField.textColor = new Color32(0, 0, 0, 255);
            textField.disabledTextColor = new Color32(80, 80, 80, 128);
            textField.color = new Color32(255, 255, 255, 255);

            return textField;
        }

        public static UIDropDown CreateDropDown(UIComponent parent)
        {
            UIDropDown dropDown = parent.AddUIComponent<UIDropDown>();

            dropDown.atlas = GetAtlas("Ingame");
            dropDown.size = new Vector2(90f, 30f);
            dropDown.listBackground = "GenericPanelLight";
            dropDown.itemHeight = 30;
            dropDown.itemHover = "ListItemHover";
            dropDown.itemHighlight = "ListItemHighlight";
            dropDown.normalBgSprite = "ButtonMenu";
            dropDown.disabledBgSprite = "ButtonMenuDisabled";
            dropDown.hoveredBgSprite = "ButtonMenuHovered";
            dropDown.focusedBgSprite = "ButtonMenu";
            dropDown.listWidth = 95;
            dropDown.listHeight = 510;
            dropDown.foregroundSpriteMode = UIForegroundSpriteMode.Stretch;
            dropDown.popupColor = new Color32(45, 52, 61, 255);
            dropDown.popupTextColor = new Color32(170, 170, 170, 255);
            dropDown.zOrder = 0;
            dropDown.textScale = 0.8f;
            dropDown.verticalAlignment = UIVerticalAlignment.Middle;
            dropDown.horizontalAlignment = UIHorizontalAlignment.Left;
            dropDown.selectedIndex = 0;
            dropDown.textFieldPadding = new RectOffset(8, 0, 8, 0);
            dropDown.itemPadding = new RectOffset(14, 0, 8, 0);

            UIButton button = dropDown.AddUIComponent<UIButton>();
            dropDown.triggerButton = button;
            button.atlas = GetAtlas("Ingame");
            button.text = "";
            button.size = dropDown.size;
            button.relativePosition = new Vector3(0f, 0f);
            button.textVerticalAlignment = UIVerticalAlignment.Middle;
            button.textHorizontalAlignment = UIHorizontalAlignment.Left;
            button.normalFgSprite = "IconDownArrow";
            button.hoveredFgSprite = "IconDownArrowHovered";
            button.pressedFgSprite = "IconDownArrowPressed";
            button.focusedFgSprite = "IconDownArrowFocused";
            button.disabledFgSprite = "IconDownArrowDisabled";
            button.foregroundSpriteMode = UIForegroundSpriteMode.Fill;
            button.horizontalAlignment = UIHorizontalAlignment.Right;
            button.verticalAlignment = UIVerticalAlignment.Middle;
            button.zOrder = 0;
            button.textScale = 0.8f;

            dropDown.eventSizeChanged += new PropertyChangedEventHandler<Vector2>((c, t) =>
            {
                button.size = t; dropDown.listWidth = (int)t.x;
            });

            return dropDown;
        }

        private static GameObject _colorFieldTemplateGo;

        public static UIColorField CreateColorField(UIComponent parent)
        {
            // v1.0.21 FIX — the OLD code cached the template's UIColorField
            // COMPONENT and cloned its gameObject four times. Once the first
            // clone was AttachUIComponent'd, Unity could reparent/destroy the
            // template component, so later clones silently failed and only two
            // of the four swatches were created (the user saw "4 -> 2 boxes").
            // Cache the ORIGINAL template GameObject instead: cloning it never
            // consumes or moves the source, so all four fields are created.
            if (_colorFieldTemplateGo == null)
            {
                UIComponent template = UITemplateManager.Get("LineTemplate");
                if (template == null) return null;
                UIColorField src = template.Find<UIColorField>("LineColor");
                if (src == null) return null;
                _colorFieldTemplateGo = src.gameObject;
            }
            if (_colorFieldTemplateGo == null) return null;

            try
            {
                GameObject clone = UnityEngine.Object.Instantiate<GameObject>(_colorFieldTemplateGo);
                if (clone == null) return null;
                UIColorField colorField = clone.GetComponent<UIColorField>();
                if (colorField == null)
                {
                    UnityEngine.Object.Destroy(clone);
                    return null;
                }
                parent.AttachUIComponent(clone);
                colorField.size = new Vector2(40f, 26f);
                colorField.pickerPosition = UIColorField.ColorPickerPosition.LeftAbove;
                return colorField;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[RVM] colour field clone failed: " + e.Message);
                return null;
            }
        }

        /// <summary>
        /// Best-effort adaptation for long translations. CS1 exposes no public
        /// text-measurement call, so estimate width from glyph counts (CJK glyphs
        /// are about twice as wide as latin ones at scale 1) and only SHRINK the
        /// label's textScale when the estimate exceeds the space it was given.
        /// Never grows text and never touches layout, so it cannot push a label
        /// into another control. Call again after a language change.
        /// </summary>
        public static void FitLabel(UILabel label, float maxWidth, float minScale)
        {
            if (label == null || string.IsNullOrEmpty(label.text) || maxWidth <= 0f) return;
            try
            {
                float baseScale = label.textScale;
                float units = 0f;
                string t = label.text;
                for (int i = 0; i < t.Length; i++)
                {
                    char c = t[i];
                    if (c == '\n') continue;
                    units += (c > 0x2e80) ? 11f : 6.2f;
                }
                float estimated = units * baseScale;
                if (estimated <= maxWidth) return;
                float fitted = baseScale * maxWidth / estimated;
                if (fitted < minScale) fitted = minScale;
                label.textScale = fitted;
            }
            catch { }
        }

        /// <summary>
        /// v1.0.22 — display an arbitrary Texture2D with the game's native
        /// UITextureSprite (a UISprite subclass made exactly for this). The
        /// v1.0.21 version wrapped the texture in a hand-built UITextureAtlas,
        /// but a ScriptableObject atlas created that way has no material, so
        /// the sprite silently rendered nothing — the icon never appeared.
        /// UITextureSprite.texture needs no atlas at all and always draws.
        /// </summary>
        public static UIComponent AddTextureSprite(
            UIComponent parent, Texture2D tex, string name, Vector2 size, Vector3 pos)
        {
            try
            {
                if (tex == null)
                {
                    Debug.LogWarning("[RVM] AddTextureSprite: null texture");
                    return null;
                }
                UITextureSprite sprite = parent.AddUIComponent<UITextureSprite>();
                sprite.name = name;
                sprite.texture = tex;
                sprite.size = size;
                sprite.relativePosition = pos;
                sprite.isInteractive = false;
                return sprite;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[RVM] AddTextureSprite failed: " + e.Message);
                return null;
            }
        }

        public static void ResizeIcon(UISprite icon, Vector2 maxSize)
        {
            icon.width = icon.spriteInfo.width;
            icon.height = icon.spriteInfo.height;

            if (icon.height == 0) return;

            float ratio = icon.width / icon.height;

            if (icon.width > maxSize.x)
            {
                icon.width = maxSize.x;
                icon.height = maxSize.x / ratio;
            }

            if (icon.height > maxSize.y)
            {
                icon.height = maxSize.y;
                icon.width = maxSize.y * ratio;
            }
        }

        private static Dictionary<string, UITextureAtlas> _atlases;

        public static UITextureAtlas GetAtlas(string name)
        {
            UITextureAtlas found;
            if (_atlases != null && _atlases.TryGetValue(name, out found) && found != null)
                return found;

            // Re-scan every time the requested atlas is missing. Caching an
            // empty/partial result at the main menu (before "Ingame" has been
            // loaded) made ALL our controls transparent for the whole session.
            _atlases = new Dictionary<string, UITextureAtlas>();
            UITextureAtlas[] atlases = Resources.FindObjectsOfTypeAll(typeof(UITextureAtlas)) as UITextureAtlas[];
            if (atlases != null)
            {
                for (int i = 0; i < atlases.Length; i++)
                {
                    if (atlases[i] == null || atlases[i].name == null) continue;
                    if (!_atlases.ContainsKey(atlases[i].name))
                        _atlases.Add(atlases[i].name, atlases[i]);
                }
            }

            if (_atlases.TryGetValue(name, out found)) return found;
            // Never throw: fall back to the first loaded atlas so UI creation
            // never aborts just because one atlas name differs by version.
            foreach (UITextureAtlas a in _atlases.Values) return a;
            return null;
        }
    }
}
