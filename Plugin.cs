using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using TMPro;

namespace CUResprite
{
	[BepInPlugin("moltenbasalt.curesprite", "Casualties Unknown Resprite", "1.2.1")]
	public class CURPlugin : BaseUnityPlugin
	{
		internal static ManualLogSource log = null!;

		public static ConfigEntry<int> configFrameIndex = null!;
		public static ConfigEntry<int> configScreenIndex = null!;
		public static ConfigEntry<int> configImageIndex = null!;
		public static ConfigEntry<int> configTextIndex = null!;

		public static List<Color> textColors = new List<Color>();
		public static List<Color> imageColors = new List<Color>();

		public static int frameIndexMax = -1;
		public static int screenIndexMax = -1;
		public static int imageIndexMax = -1;
		public static int textIndexMax = -1;

		public static Assembly assembly = typeof(CURPlugin).Assembly;
		public static string assetsPath = Path.Join(Path.GetDirectoryName(assembly.Location), "assets");
		public static Dictionary<string, byte[]> sprites = new Dictionary<string, byte[]>();

		private void Awake()
		{
			log = base.Logger;

			string assetsPath = Path.Join(Path.GetDirectoryName(assembly.Location), "assets");
			LoadAssets(assetsPath);

			configFrameIndex = Config.Bind("General", "frameIndex", 0, "Health panel frame theme index");
			configScreenIndex = Config.Bind("General", "screenIndex", 0, "Health panel screen theme index");
			configImageIndex = Config.Bind("General", "imageIndex", 0, "Health panel image theme index");
			configTextIndex = Config.Bind("General", "textIndex", 0, "Health panel text theme index");

			for (int i = 0; sprites.ContainsKey("computerFrame." + i) &&
							sprites.ContainsKey("skillsFrame." + i) &&
							sprites.ContainsKey("timeFrame." + i); i++) frameIndexMax += 1;

			for (int i = 0; sprites.ContainsKey("computerScreen." + i) &&
							sprites.ContainsKey("skillsScreen." + i) &&
							sprites.ContainsKey("timeScreen." + i); i++) screenIndexMax += 1;

			foreach (string line in File.ReadAllLines(Path.Join(assetsPath, "imageColors.txt")))
			{
				if (ColorUtility.TryParseHtmlString(line, out Color color))
				{
					imageColors.Add(color);
					imageIndexMax += 1;
				}
			}

			foreach (string line in File.ReadAllLines(Path.Join(assetsPath, "textColors.txt")))
			{
				if (ColorUtility.TryParseHtmlString(line, out Color color))
				{
					textColors.Add(color);
					textIndexMax += 1;
				}
			}

			Harmony harmony = new Harmony("moltenbasalt.curesprite");
			harmony.PatchAll();
		}

		public static void LoadAssets(string assetsPath)
		{
			sprites.Clear();

			if (!Directory.Exists(assetsPath)) return;

			IEnumerable<string> files = Directory.EnumerateFiles(assetsPath, "*.png", SearchOption.AllDirectories);

			foreach (string file in files)
			{
				byte[] fileData = File.ReadAllBytes(file);
				string fileName = Path.GetFileNameWithoutExtension(file);
				sprites.Add(fileName, fileData);
			}
		}

		public static Sprite LoadSprite(string fileName)
		{
			Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
			texture.filterMode = FilterMode.Point;

			if (CURPlugin.sprites.TryGetValue(fileName, out byte[] fileData)) ImageConversion.LoadImage(texture, fileData);

			Rect textureRect = new Rect(0.0f, 0.0f, texture.width, texture.height);
			Vector2 texturePivot = new Vector2(0.5f, 0.5f);
			float ppu = 100.0f / 3.0f;

			return Sprite.Create(texture, textureRect, texturePivot, ppu);
		}

		public static void SwapImage(Image image, string fileName, bool destroy = true)
		{
			if (sprites.TryGetValue(fileName, out byte[] fileData))
			{
				Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
				texture.filterMode = FilterMode.Point;
				texture.name = fileName;

				ImageConversion.LoadImage(texture, fileData);

				Rect textureRect = new Rect(0.0f, 0.0f, texture.width, texture.height);
				Vector2 texturePivot = new Vector2(0.5f, 0.5f);

				Sprite sprite = Sprite.Create(texture, textureRect, texturePivot, 100.0f / 3.0f);

				if (destroy) GameObject.Destroy(image.sprite);
				image.sprite = sprite;
				image.SetNativeSize();
			}
		}

		public static GameObject AttachBackground(Transform parent)
		{
			GameObject element = new GameObject("AttachedBackground");

			element.AddComponent<CanvasRenderer>();
			element.AddComponent<RectTransform>();
			Image image = element.AddComponent<Image>();

			element.transform.SetParent(parent, false);
			element.transform.SetAsFirstSibling();

			return element;
		}

		public static GameObject AttachButton(Transform parent, string fileName, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPosition, UnityAction function)
		{
			GameObject element = new GameObject("AttachedButton");

			element.AddComponent<CanvasRenderer>();
			RectTransform rect = element.AddComponent<RectTransform>();
			Image image = element.AddComponent<Image>();
			Button button = element.AddComponent<Button>();

			rect.anchorMin = anchorMin;
			rect.anchorMax = anchorMax;
			rect.anchoredPosition = anchoredPosition;
			element.transform.SetParent(parent, false);

			image.sprite = LoadSprite(fileName);
			image.SetNativeSize();

			// keep these buttons out of the keyboard focus chain: space is the event system
			// submit key, so a selected button would fire again on every jump
			Navigation navigation = button.navigation;
			navigation.mode = Navigation.Mode.None;
			button.navigation = navigation;

			button.onClick.AddListener(function);
			button.onClick.AddListener(() =>
			{
				if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
			});

			return element;
		}
	}

	[HarmonyPatch(typeof(Resources), nameof(Resources.Load), new Type[] {typeof(string), typeof(Type)})]
	public static class OverrideResource
	{
		private static void Postfix(ref UnityEngine.Object __result)
		{
			if (__result is null) return;

			if (__result is Sprite)
			{
				Sprite sprite = (Sprite)__result;
				string nameRes = sprite.name + "." + sprite.texture.width + "." + sprite.texture.height;

				if (CURPlugin.sprites.TryGetValue(nameRes, out byte[] fileData)) ImageConversion.LoadImage(sprite.texture, fileData);
			}


			else if (__result is GameObject)
			{
				GameObject gameObject = (GameObject)__result;

				SpriteRenderer[] spriteRenderers = gameObject.GetComponentsInChildren<SpriteRenderer>();
				LineRenderer[] lineRenderers = gameObject.GetComponentsInChildren<LineRenderer>();
				Image image = gameObject.GetComponent<Image>();

				// it's an usual object
				foreach (SpriteRenderer spriteRenderer in spriteRenderers)
				{
					if (spriteRenderer.sprite == null) return;

					string nameRes = spriteRenderer.sprite.name + "." + spriteRenderer.sprite.texture.width + "." + spriteRenderer.sprite.texture.height;

					if (CURPlugin.sprites.TryGetValue(nameRes, out byte[] fileData)) ImageConversion.LoadImage(spriteRenderer.sprite.texture, fileData);
				}

				// it's grabber plants or legs
				foreach (LineRenderer lineRenderer in lineRenderers)
				{
					if (lineRenderer.material == null) return;
					if (lineRenderer.material.mainTexture == null) return;

					Texture2D texture = (Texture2D)lineRenderer.material.mainTexture;

					string nameRes = texture.name + "." + texture.width + "." + texture.height;

					if (CURPlugin.sprites.TryGetValue(nameRes, out byte[] fileData)) ImageConversion.LoadImage(texture, fileData);
				}

				// it's ui
				if (image != null)
				{
					if (image.sprite == null) return;

					string nameRes = image.sprite.name + "." + image.sprite.texture.width + "." + image.sprite.texture.height;

					if (CURPlugin.sprites.TryGetValue(nameRes, out byte[] fileData)) ImageConversion.LoadImage(image.sprite.texture, fileData);
				}
			}
		}
	}

	// There's probably a better way of doing this but who cares
	[HarmonyPatch(typeof(WorldGeneration), "InstantiateWorld")]
	public static class TrySwapAll
	{
		private static void Postfix()
		{
			CURPlugin.LoadAssets(CURPlugin.assetsPath);

			var found = Resources.FindObjectsOfTypeAll<Texture2D>();

			foreach (Texture2D texture in found) {
				string nameRes = texture.name + "." + texture.width + "." + texture.height;

				if (CURPlugin.sprites.TryGetValue(nameRes, out byte[] fileData)) ImageConversion.LoadImage(texture, fileData);
			}
		}
	}

	[HarmonyPatch(typeof(WoundView), "Start")]
	public static class CustomWoundView
	{
		static WoundView instance = null!;
		static GameObject woundView = null!;

		static GameObject computerStats = null!;
		static GameObject computerEcg = null!;
		static GameObject computerLimb = null!;

		static GameObject computerFrame = null!;
		static GameObject computerScreen = null!;

		static GameObject skillsFrame = null!;
		static GameObject skillsScreen = null!;

		static GameObject timeFrame = null!;
		static GameObject timeScreen = null!;

		static GameObject modeToggle = null!;
		static Button modeToggleButton = null!;

		static GameObject buttonFrame = null!;
		static GameObject buttonScreen = null!;
		static GameObject buttonText = null!;
		static GameObject buttonImage = null!;

		static TextMeshProUGUI[] texts = null!;
		static Image[] images = null!;
		static RawImage ecgImage = null!;
		static Image modeToggleImage = null!;

		static List<Image> substanceImages = new List<Image>();
		static readonly Dictionary<Texture2D, Sprite> flattened = new Dictionary<Texture2D, Sprite>();

		private static void ToggleFrame()
		{
			CURPlugin.configFrameIndex.Value = (CURPlugin.configFrameIndex.Value + 1) % (CURPlugin.frameIndexMax + 1);
			SetFrameColor(CURPlugin.configFrameIndex.Value);
		}

		private static void ToggleScreen()
		{
			CURPlugin.configScreenIndex.Value = (CURPlugin.configScreenIndex.Value + 1) % (CURPlugin.screenIndexMax + 1);
			SetScreenColor(CURPlugin.configScreenIndex.Value);
		}

		private static void ToggleText()
		{
			CURPlugin.configTextIndex.Value = (CURPlugin.configTextIndex.Value + 1) % (CURPlugin.textIndexMax + 1);
			SetTextColor(CURPlugin.configTextIndex.Value);
		}

		private static void ToggleImage()
		{
			CURPlugin.configImageIndex.Value = (CURPlugin.configImageIndex.Value + 1) % (CURPlugin.imageIndexMax + 1);
			SetImageColor(CURPlugin.configImageIndex.Value);
		}

		private static void SetTextColor(int index)
		{
			Color color = CURPlugin.textColors[index];

			instance.normalTextColor = color.linear;
			foreach (TextMeshProUGUI text in texts)
			{
				if (text == null) continue;

				text.color = color.linear;
			}
		}

		private static void SetImageColor(int index)
		{
			Color color = CURPlugin.imageColors[index];

			if (ecgImage != null) ecgImage.color = color;
			if (modeToggleImage != null) modeToggleImage.color = color;
			foreach (Image image in images)
			{
				if (image == null) continue;

				image.color = new Color(color.r, color.g, color.b, image.color.a);
			}
		}

		private static void SetFrameColor(int index)
		{
			CURPlugin.SwapImage(computerFrame.GetComponent<Image>(), "computerFrame." + index);
			CURPlugin.SwapImage(skillsFrame.GetComponent<Image>(), "skillsFrame." + index);
			CURPlugin.SwapImage(timeFrame.GetComponent<Image>(), "timeFrame." + index);
		}

		private static void SetScreenColor(int index)
		{
			CURPlugin.SwapImage(computerScreen.GetComponent<Image>(), "computerScreen." + index);
			CURPlugin.SwapImage(skillsScreen.GetComponent<Image>(), "skillsScreen." + index);
			CURPlugin.SwapImage(timeScreen.GetComponent<Image>(), "timeScreen." + index);
		}

		// the opiate and toxin icons use sprites with colour baked in, so a plain tint would
		// only multiply. they are driven again every frame because the panel rebuilds them.
		private static List<Image> CollectSubstanceImages(WoundView view)
		{
			List<Image> found = new List<Image>();

			if (view.radFill != null) found.Add(view.radFill.GetComponent<Image>());
			if (view.opiumFill != null) found.Add(view.opiumFill.GetComponent<Image>());
			if (view.toxinFill != null) found.Add(view.toxinFill.GetComponent<Image>());
			if (view.opiumBack != null) found.Add(view.opiumBack);
			if (view.toxinBack != null) found.Add(view.toxinBack);
			if (view.cargoImage != null) found.Add(view.cargoImage);

			foreach (Image image in view.GetComponentsInChildren<Image>(true))
			{
				if (IsSubstance(image)) found.Add(image);
			}

			found.RemoveAll(image => image == null);
			substanceImages = found.Distinct().ToList();

			return substanceImages;
		}

		internal static void ApplySubstanceTheme()
		{
			if (instance == null) return;

			if (substanceImages.Count == 0 || substanceImages.Exists(image => image == null))
			{
				CollectSubstanceImages(instance);
			}

			if (substanceImages.Count == 0 || CURPlugin.imageColors.Count == 0) return;

			Color color = CURPlugin.imageColors[Math.Min(CURPlugin.configImageIndex.Value, CURPlugin.imageIndexMax)];

			foreach (Image image in substanceImages)
			{
				if (image == null) continue;
				if (!IsSubstance(image)) continue;

				Flatten(image);

				float alpha = image.name.ToLowerInvariant().Contains("fill") ? 1f : image.color.a;
				image.color = new Color(color.r, color.g, color.b, alpha);
			}
		}

		private static bool IsSubstance(Image image)
		{
			return IsSubstanceName(image.name) || (image.sprite != null && IsSubstanceName(image.sprite.name));
		}

		private static bool IsSubstanceName(string name)
		{
			if (string.IsNullOrEmpty(name)) return false;

			string lower = name.ToLowerInvariant();

			return lower.Contains("opiate") || lower.Contains("opium") || lower.Contains("toxin") || lower.Contains("venom");
		}

		private static void Flatten(Image image)
		{
			if (image == null || image.sprite == null) return;

			Sprite original = image.sprite;

			if (original.name.StartsWith("flat_")) return;

			Texture2D source = original.texture;

			if (source == null) return;

			Sprite flat;

			if (!flattened.TryGetValue(source, out flat))
			{
				if (!source.isReadable) return;

				Color32[] pixels = source.GetPixels32();

				for (int i = 0; i < pixels.Length; i++)
				{
					pixels[i].r = 255;
					pixels[i].g = 255;
					pixels[i].b = 255;
				}

				Texture2D texture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
				texture.filterMode = source.filterMode;
				texture.SetPixels32(pixels);
				texture.Apply();

				Vector2 pivot = new Vector2(original.pivot.x / original.rect.width, original.pivot.y / original.rect.height);

				flat = Sprite.Create(texture, original.rect, pivot, original.pixelsPerUnit, 0, SpriteMeshType.FullRect, original.border);
				flat.name = "flat_" + source.name;

				flattened[source] = flat;
			}

			image.sprite = flat;
		}

		private static void Postfix(WoundView __instance)
		{
			instance = __instance;
			woundView = Camera.main.transform.Find("Canvas/WoundView").gameObject;

			computerStats = woundView.transform.Find("StatMenu").gameObject;
			computerEcg = woundView.transform.Find("StatMenu/ECG").gameObject;
			computerLimb = woundView.transform.Find("LimbView").gameObject;

			computerFrame = woundView.transform.Find("ComputerBack").gameObject;
			computerScreen = CURPlugin.AttachBackground(computerFrame.transform);

			skillsFrame = woundView.transform.Find("SkillsBack").gameObject;
			skillsScreen = CURPlugin.AttachBackground(skillsFrame.transform);

			timeFrame = woundView.transform.Find("TimeBack").gameObject;
			timeScreen = CURPlugin.AttachBackground(timeFrame.transform);

			modeToggle = woundView.transform.Find("ModeToggle").gameObject;
			modeToggleImage = modeToggle.GetComponent<Image>();
			modeToggleButton = modeToggle.GetComponent<Button>();

			GameObject doll = woundView.transform.Find("Limbs").gameObject;
			Image[] dollImages = doll.GetComponentsInChildren<Image>();

			foreach (Image image in dollImages)
			{
				CURPlugin.SwapImage(image, image.mainTexture.name + "." + image.sprite.rect.width + "." + image.sprite.rect.height, false);
				CURPlugin.SwapImage(image, image.mainTexture.name, false);
			}

			// return if there's not enough assets for health panel themes
			if (!CURPlugin.sprites.ContainsKey("button") ||
				CURPlugin.frameIndexMax < 0 ||
				CURPlugin.screenIndexMax < 0 ||
				CURPlugin.imageIndexMax < 0 ||
				CURPlugin.textIndexMax < 0 ) return;

			// extra .01 to prevent stretching at edges somehow
			buttonFrame = CURPlugin.AttachButton(computerFrame.transform, "button", new Vector2(1.0f, 1.0f), new Vector2(1.0f, 1.0f), new Vector2(-60.0f, -65.01f), ToggleScreen);
			buttonScreen = CURPlugin.AttachButton(computerFrame.transform, "button", new Vector2(1.0f, 1.0f), new Vector2(1.0f, 1.0f), new Vector2(-60.0f, -91.01f), ToggleFrame);
			buttonImage = CURPlugin.AttachButton(computerFrame.transform, "button", new Vector2(1.0f, 1.0f), new Vector2(1.0f, 1.0f), new Vector2(-60.0f, -118.01f), ToggleImage);
			buttonText = CURPlugin.AttachButton(computerFrame.transform, "button", new Vector2(1.0f, 1.0f), new Vector2(1.0f, 1.0f), new Vector2(-60.0f, -145.01f), ToggleText);

			List<Image> statImages = computerStats.GetComponentsInChildren<Image>(true).Skip(1).Where(image => (image.name != "OvereatFill") && (image.name != "OverhydrateFill") && (image.name != "HemothoraxFill")).ToList();
			List<Image> limbImages = computerLimb.GetComponentsInChildren<Image>().Skip(1).ToList();
			List<Image> skillImages = skillsFrame.GetComponentsInChildren<Image>().Skip(2).ToList();

			images = statImages.Concat(limbImages).Concat(skillImages).Concat(CollectSubstanceImages(__instance)).Distinct().ToArray();
			texts = woundView.GetComponentsInChildren<TextMeshProUGUI>();
			ecgImage = computerEcg.GetComponent<RawImage>();

			ColorBlock colors = modeToggleButton.colors;
			colors.normalColor = new Color(1.0f, 1.0f, 1.0f);
			colors.highlightedColor = new Color(0.9f, 0.9f, 0.9f);
			colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
			modeToggleButton.colors = colors;

			SetScreenColor(Math.Min(CURPlugin.configScreenIndex.Value, CURPlugin.screenIndexMax));
			SetFrameColor(Math.Min(CURPlugin.configFrameIndex.Value, CURPlugin.frameIndexMax));
			SetTextColor(Math.Min(CURPlugin.configTextIndex.Value, CURPlugin.textIndexMax));
			SetImageColor(Math.Min(CURPlugin.configImageIndex.Value, CURPlugin.imageIndexMax));
		}
	}

	[HarmonyPatch(typeof(WoundView), "UpdateView")]
	public static class KeepSubstanceTheme
	{
		private static void Postfix()
		{
			CustomWoundView.ApplySubstanceTheme();
		}
	}
}
