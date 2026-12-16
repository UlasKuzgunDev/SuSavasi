#if !UNITY_SERVER
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using WaterWar.Client.Hud;

namespace WaterWar.Art.Editor
{
    // Create the HUD prefab. Never overwrite an existing prefab; only add missing parts to it.
    public static class HudCreator
    {
        public const string UiFolder = ArtPaths.ArtRoot + "/UI";
        public const string HudPrefabPath = UiFolder + "/HUD.prefab";

        const string AlertRootName = "StoneAlerts";
        const int AlertLineCount = StoneAlertFeed.DefaultMaxEntries;
        const float AlertLineHeight = 72f;
        const float AlertLineWidth = 1400f;
        const float AlertBottomOffset = 120f;
        const int AlertFontSize = 60;
        const string SpriteResource = "UI/Skin/UISprite.psd";
        const string DotSpriteResource = "UI/Skin/Knob.psd";

        static readonly Color BarBackground = new Color(0.05f, 0.1f, 0.2f, 0.65f);
        static readonly Color HealthColor = new Color(1f, 0.38f, 0.45f, 1f);
        static readonly Color WaterColor = new Color(0.2f, 0.58f, 1f, 1f);
        static readonly Color Outline = new Color(0f, 0.05f, 0.15f, 0.9f);

        // Replace only the StoneAlerts subtree (and its PlayerHud wiring) with the current defaults.
        [MenuItem("Tools/Art/Rebuild HUD Stone Alerts")]
        public static void RebuildStoneAlerts()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath) == null)
            {
                Debug.LogError($"Rebuild HUD Stone Alerts: {HudPrefabPath} not found.");
                return;
            }
            AddMissingAlertArea(true);
        }

        [MenuItem("Tools/Art/Create HUD")]
        public static void CreateHud()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath) != null)
            {
                AddMissingAlertArea();
                return;
            }

            var sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>(SpriteResource);
            var dotSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>(DotSpriteResource);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (sprite == null || dotSprite == null || font == null)
            {
                Debug.LogError($"Create HUD: failed, built-in sprite or font not found. {HudPrefabPath} was not created.");
                return;
            }

            if (!AssetDatabase.IsValidFolder(UiFolder))
                AssetDatabase.CreateFolder(ArtPaths.ArtRoot, "UI");

            GameObject root = null;
            try
            {
                root = new GameObject("HUD");
                if (!BuildHud(root, sprite, dotSprite, font))
                {
                    Debug.LogError($"Create HUD: failed, wiring is incomplete. {HudPrefabPath} was not created.");
                    return;
                }

                var saved = PrefabUtility.SaveAsPrefabAsset(root, HudPrefabPath, out bool success);
                if (success && saved != null)
                    Debug.Log($"Create HUD: created: {HudPrefabPath}");
                else
                    Debug.LogError($"Create HUD: failed to save {HudPrefabPath}");
            }
            catch (System.Exception e)
            {
                Debug.LogError($"Create HUD: failed with exception, {HudPrefabPath} was not created. {e}");
            }
            finally
            {
                if (root != null)
                    Object.DestroyImmediate(root);
            }
        }

        // Add only the stone alert area to an existing prefab. Touch nothing else; do nothing when already wired.
        static void AddMissingAlertArea(bool rebuild = false)
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
            {
                Debug.LogError("Create HUD: built-in font not found, stone alert area was not added.");
                return;
            }

            GameObject contents = null;
            try
            {
                contents = PrefabUtility.LoadPrefabContents(HudPrefabPath);
                var hud = contents.GetComponent<PlayerHud>();
                if (hud == null)
                {
                    Debug.LogError($"Create HUD: {HudPrefabPath} has no PlayerHud, stone alert area was not added.");
                    return;
                }

                var so = new SerializedObject(hud);
                if (!rebuild && AlertAreaWired(so))
                {
                    Debug.Log($"Create HUD: skipped (exists, stone alerts present): {HudPrefabPath}");
                    return;
                }

                var existing = contents.transform.Find(AlertRootName);
                if (existing != null)
                {
                    if (!rebuild)
                    {
                        Debug.LogWarning($"Create HUD: {AlertRootName} exists but PlayerHud is not wired to it; skipped to avoid a duplicate. Wire alertRoot and alertLines by hand.");
                        return;
                    }
                    Object.DestroyImmediate(existing.gameObject);
                }
                if (!WireAlertArea(so, contents.transform, font))
                {
                    Debug.LogError($"Create HUD: stone alert wiring failed, {HudPrefabPath} was not changed.");
                    return;
                }
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(contents, HudPrefabPath, out bool success);
                Debug.Log(success
                    ? $"Create HUD: added stone alert area to existing {HudPrefabPath}"
                    : $"Create HUD: failed to save {HudPrefabPath}");
            }
            catch (System.Exception e)
            {
                Debug.LogError($"Create HUD: failed with exception, stone alert area was not added. {e}");
            }
            finally
            {
                if (contents != null)
                    PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        static bool AlertAreaWired(SerializedObject so)
        {
            var root = so.FindProperty("alertRoot");
            var lines = so.FindProperty("alertLines");
            if (root == null || lines == null || root.objectReferenceValue == null || lines.arraySize == 0)
                return false;
            for (int i = 0; i < lines.arraySize; i++)
                if (lines.GetArrayElementAtIndex(i).objectReferenceValue == null)
                    return false;
            return true;
        }

        static bool WireAlertArea(SerializedObject so, Transform parent, Font font)
        {
            var root = CreateAlertArea(parent, font, out var lines);
            bool ok = Wire(so, "alertRoot", root);
            var property = so.FindProperty("alertLines");
            if (property == null)
            {
                Debug.LogError("Create HUD: PlayerHud has no serialized field 'alertLines'.");
                return false;
            }
            property.arraySize = lines.Length;
            for (int i = 0; i < lines.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = lines[i];
            return ok;
        }

        // Stack above screen center, growing upward; line 0 (newest) is lowest, just above the crosshair. Each line is hidden until used.
        static GameObject CreateAlertArea(Transform parent, Font font, out Text[] lines)
        {
            var area = CreateRect(AlertRootName, parent);
            area.anchorMin = area.anchorMax = new Vector2(0.5f, 0.5f);
            area.pivot = new Vector2(0.5f, 0f);
            area.anchoredPosition = new Vector2(0f, AlertBottomOffset);
            area.sizeDelta = new Vector2(AlertLineWidth, AlertLineCount * AlertLineHeight);

            lines = new Text[AlertLineCount];
            for (int i = 0; i < AlertLineCount; i++)
            {
                var line = CreateText(area, $"Line{i}", "", font, AlertFontSize, TextAnchor.MiddleCenter);
                line.supportRichText = true;
                var rect = line.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
                rect.pivot = new Vector2(0.5f, 0f);
                rect.anchoredPosition = new Vector2(0f, i * AlertLineHeight);
                rect.sizeDelta = new Vector2(AlertLineWidth, AlertLineHeight);
                line.gameObject.SetActive(false);
                lines[i] = line;
            }
            area.gameObject.SetActive(false);
            return area.gameObject;
        }

        // Build the hierarchy and wire PlayerHud. Return false if any reference is missing.
        static bool BuildHud(GameObject root, Sprite sprite, Sprite dotSprite, Font font)
        {
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            var hud = root.AddComponent<PlayerHud>();

            // Bottom-left: wetness bar above the health bar.
            CreateBar(root.transform, "HealthBar", "Can", sprite, font, HealthColor,
                new Vector2(0f, 0f), new Vector2(60f, 60f), new Vector2(520f, 44f), "0 / 0", out var healthFill, out var healthText);
            CreateBar(root.transform, "WetnessBar", "Islaklık", sprite, font, PlayerHud.DefaultWetnessColor,
                new Vector2(0f, 0f), new Vector2(60f, 124f), new Vector2(520f, 30f), null, out var wetnessFill, out _);
            var marker = CreateMarker(wetnessFill.rectTransform, sprite);

            // Bottom-right: water bar.
            CreateBar(root.transform, "WaterBar", "Su", sprite, font, WaterColor,
                new Vector2(1f, 0f), new Vector2(-60f, 60f), new Vector2(520f, 44f), "0 / 0", out var waterFill, out var waterText);

            CreateCrosshair(root.transform, dotSprite);
            var respawnRoot = CreateRespawnOverlay(root.transform, sprite, font, out var respawnText);

            var so = new SerializedObject(hud);
            bool ok = true;
            ok &= Wire(so, "healthFill", healthFill);
            ok &= Wire(so, "healthText", healthText);
            ok &= Wire(so, "wetnessFill", wetnessFill);
            ok &= Wire(so, "sickThresholdMarker", marker);
            ok &= Wire(so, "waterFill", waterFill);
            ok &= Wire(so, "waterText", waterText);
            ok &= Wire(so, "respawnRoot", respawnRoot);
            ok &= Wire(so, "respawnText", respawnText);
            ok &= WireAlertArea(so, root.transform, font);
            so.ApplyModifiedPropertiesWithoutUndo();

            respawnRoot.SetActive(false);
            return ok;
        }

        static bool Wire(SerializedObject so, string propertyName, Object value)
        {
            var property = so.FindProperty(propertyName);
            if (property == null)
            {
                Debug.LogError($"Create HUD: PlayerHud has no serialized field '{propertyName}'.");
                return false;
            }
            if (value == null)
            {
                Debug.LogError($"Create HUD: reference '{propertyName}' was not created.");
                return false;
            }
            property.objectReferenceValue = value;
            return true;
        }

        // valueContent null means the bar has no value text.
        static RectTransform CreateBar(Transform parent, string name, string label, Sprite sprite, Font font, Color fillColor,
            Vector2 anchor, Vector2 position, Vector2 size, string valueContent, out Image fill, out Text valueText)
        {
            var bar = CreateRect(name, parent);
            bar.anchorMin = bar.anchorMax = bar.pivot = anchor;
            bar.anchoredPosition = position;
            bar.sizeDelta = size;
            AddImage(bar.gameObject, sprite, BarBackground, Image.Type.Sliced);

            var fillRect = CreateRect("Fill", bar);
            Stretch(fillRect, 4f);
            fill = AddImage(fillRect.gameObject, sprite, fillColor, Image.Type.Filled);
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = 0;
            fill.fillAmount = 0f;

            var labelText = CreateText(bar, "Label", label, font, 22, TextAnchor.MiddleLeft);
            Stretch(labelText.rectTransform, 12f);

            valueText = null;
            if (valueContent != null)
            {
                valueText = CreateText(bar, "Value", valueContent, font, 22, TextAnchor.MiddleRight);
                Stretch(valueText.rectTransform, 12f);
            }
            return bar;
        }

        // Parent the marker to the fill rect so its anchors map to the fill end.
        static RectTransform CreateMarker(RectTransform fillRect, Sprite sprite)
        {
            var marker = CreateRect("SickThreshold", fillRect);
            marker.anchorMin = new Vector2(0.7f, 0f);
            marker.anchorMax = new Vector2(0.7f, 1f);
            marker.pivot = new Vector2(0.5f, 0.5f);
            marker.sizeDelta = new Vector2(6f, 12f);
            marker.anchoredPosition = Vector2.zero;
            AddImage(marker.gameObject, sprite, new Color(1f, 1f, 1f, 0.95f), Image.Type.Simple);
            return marker;
        }

        static void CreateCrosshair(Transform parent, Sprite dotSprite)
        {
            var back = CreateRect("Crosshair", parent);
            SetCenter(back, 14f);
            AddImage(back.gameObject, dotSprite, Outline, Image.Type.Simple);
            var dot = CreateRect("Dot", back);
            SetCenter(dot, 8f);
            AddImage(dot.gameObject, dotSprite, Color.white, Image.Type.Simple);
        }

        static GameObject CreateRespawnOverlay(Transform parent, Sprite sprite, Font font, out Text text)
        {
            var overlay = CreateRect("RespawnOverlay", parent);
            Stretch(overlay, 0f);
            AddImage(overlay.gameObject, sprite, new Color(0f, 0.05f, 0.15f, 0.55f), Image.Type.Simple);
            text = CreateText(overlay, "RespawnText", "", font, 64, TextAnchor.MiddleCenter);
            Stretch(text.rectTransform, 0f);
            return overlay.gameObject;
        }

        // Text creation is isolated here so switching to TextMeshPro later touches only this method.
        static Text CreateText(Transform parent, string name, string content, Font font, int size, TextAnchor alignment)
        {
            var rect = CreateRect(name, parent);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.alignment = alignment;
            text.color = Color.white;
            text.text = content;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            var outline = rect.gameObject.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = Outline;
            outline.effectDistance = new Vector2(2f, -2f);
            return text;
        }

        static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static Image AddImage(GameObject go, Sprite sprite, Color color, Image.Type type)
        {
            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.type = type;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static void Stretch(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        static void SetCenter(RectTransform rect, float size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(size, size);
        }
    }
}
#endif
