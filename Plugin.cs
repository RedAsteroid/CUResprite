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
using UnityEngine.Events;
using TMPro;

namespace CUResprite
{
	[BepInPlugin("moltenbasalt.curesprite", "Casualties Unknown Resprite", "1.1.0")]
	public class CURPlugin : BaseUnityPlugin
	{
		internal static ManualLogSource log = null!;

		public static ConfigEntry<int> configFrameIndex = null!;
		public static ConfigEntry<int> configScreenIndex = null!;
		public static ConfigEntry<int> configImageIndex = null!;
		public static ConfigEntry<int> configTextIndex = null!;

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

			button.onClick.AddListener(function);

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

		private static Color[] textThemes =
		{
			new Color(0.34f, 0.87f, 0.52f),
			new Color(0.87f, 0.4f, 0.34f),
			new Color(0.87f, 0.6f, 0.34f),
			new Color(0.56f, 0.87f, 0.34f),
			new Color(0.34f, 0.87f, 0.71f),
			new Color(0.34f, 0.82f, 0.87f),
			new Color(0.26f, 0.58f, 0.87f),
			new Color(0.67f, 0.42f, 0.88f),
			new Color(0.9f, 0.54f, 0.93f),
			new Color(0.9f, 1.0f, 1.0f),
			new Color(0.61f, 0.7f, 0.76f),
			new Color(0.24f, 0.47f, 0.51f),
			new Color(0.61f, 0.37f, 0.24f),
			new Color(0.78f, 0.87f, 0.53f)
		};
		private static Color[] imageThemes =
		{
			new Color(0.34f, 0.87f, 0.52f),
			new Color(0.87f, 0.4f, 0.34f),
			new Color(0.87f, 0.6f, 0.34f),
			new Color(0.56f, 0.87f, 0.34f),
			new Color(0.34f, 0.87f, 0.71f),
			new Color(0.34f, 0.82f, 0.87f),
			new Color(0.26f, 0.58f, 0.87f),
			new Color(0.67f, 0.42f, 0.88f),
			new Color(0.9f, 0.54f, 0.93f),
			new Color(0.9f, 1.0f, 1.0f),
			new Color(0.61f, 0.7f, 0.76f),
			new Color(0.24f, 0.47f, 0.51f),
			new Color(0.61f, 0.37f, 0.24f),
			new Color(0.78f, 0.87f, 0.53f)
		};

		private static void ToggleFrame()
		{
			CURPlugin.configFrameIndex.Value = (CURPlugin.configFrameIndex.Value + 1) % 14;
			SetScreenColor(CURPlugin.configFrameIndex.Value);
		}

		private static void ToggleScreen()
		{
			CURPlugin.configScreenIndex.Value = (CURPlugin.configScreenIndex.Value + 1) % 14;
			SetFrameColor(CURPlugin.configScreenIndex.Value);
		}

		private static void ToggleText()
		{
			CURPlugin.configTextIndex.Value = (CURPlugin.configTextIndex.Value + 1) % 14;
			SetTextColor(CURPlugin.configTextIndex.Value, texts, instance);
		}

		private static void ToggleImage()
		{
			CURPlugin.configImageIndex.Value = (CURPlugin.configImageIndex.Value + 1) % 14;
			SetImageColor(CURPlugin.configImageIndex.Value, images);
		}

		private static void SwapImage(Image image, string fileName)
		{
			if (CURPlugin.sprites.TryGetValue(fileName, out byte[] fileData))
			{
				Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
				texture.filterMode = FilterMode.Point;

				ImageConversion.LoadImage(texture, fileData);

				Rect textureRect = new Rect(0.0f, 0.0f, texture.width, texture.height);
				Vector2 texturePivot = new Vector2(0.5f, 0.5f);

				Sprite sprite = Sprite.Create(texture, textureRect, texturePivot, 100.0f / 3.0f);

				GameObject.Destroy(image.sprite);
				image.sprite = sprite;
				image.SetNativeSize();
			}
		}

		private static void SetTextColor(int index, TextMeshProUGUI[] texts, WoundView instance)
		{
			Color color = textThemes[index];

			instance.normalTextColor = color.linear;
			foreach (TextMeshProUGUI text in texts) text.color = color.linear;
		}

		private static void SetImageColor(int index, Image[] images)
		{
			Color color = imageThemes[index];

			ecgImage.color = color;
			modeToggleImage.color = color;
			foreach (Image image in images)
			{
				image.color = new Color(color.r, color.g, color.b, image.color.a);
			}
		}

		private static void SetFrameColor(int index)
		{
			SwapImage(computerFrame.GetComponent<Image>(), "computerFrame." + index);
			SwapImage(skillsFrame.GetComponent<Image>(), "skillsFrame." + index);
			SwapImage(timeFrame.GetComponent<Image>(), "timeFrame." + index);
		}

		private static void SetScreenColor(int index)
		{
			SwapImage(computerScreen.GetComponent<Image>(), "computerScreen." + index);
			SwapImage(skillsScreen.GetComponent<Image>(), "skillsScreen." + index);
			SwapImage(timeScreen.GetComponent<Image>(), "timeScreen." + index);
		}

		private static void Postfix(WoundView __instance)
		{
			// if there's no button user probably doesn't want themes
			if (!CURPlugin.sprites.ContainsKey("button")) return;

			instance = __instance;
			woundView = GameObject.Find("WoundView");

			computerStats = GameObject.Find("StatMenu");
			computerEcg = GameObject.Find("StatMenu/ECG");
			computerLimb = GameObject.Find("LimbView");

			computerFrame = GameObject.Find("ComputerBack");
			computerScreen = CURPlugin.AttachBackground(computerFrame.transform);

			skillsFrame = GameObject.Find("SkillsBack");
			skillsScreen = CURPlugin.AttachBackground(skillsFrame.transform);

			timeFrame = GameObject.Find("TimeBack");
			timeScreen = CURPlugin.AttachBackground(timeFrame.transform);

			modeToggle = GameObject.Find("ModeToggle");
			modeToggleImage = modeToggle.GetComponent<Image>();
			modeToggleButton = modeToggle.GetComponent<Button>();

			// extra .01 to prevent stretching at edges somehow
			buttonFrame = CURPlugin.AttachButton(computerFrame.transform, "button", new Vector2(1.0f, 1.0f), new Vector2(1.0f, 1.0f), new Vector2(-60.0f, -65.01f), ToggleFrame);
			buttonScreen = CURPlugin.AttachButton(computerFrame.transform, "button", new Vector2(1.0f, 1.0f), new Vector2(1.0f, 1.0f), new Vector2(-60.0f, -91.01f), ToggleScreen);
			buttonImage = CURPlugin.AttachButton(computerFrame.transform, "button", new Vector2(1.0f, 1.0f), new Vector2(1.0f, 1.0f), new Vector2(-60.0f, -118.01f), ToggleImage);
			buttonText = CURPlugin.AttachButton(computerFrame.transform, "button", new Vector2(1.0f, 1.0f), new Vector2(1.0f, 1.0f), new Vector2(-60.0f, -145.01f), ToggleText);

			List<Image> statImages = computerStats.GetComponentsInChildren<Image>().Skip(1).Where(image => (image.name != "OvereatFill") && (image.name != "OverhydrateFill") && (image.name != "HemothoraxFill")).ToList();
			List<Image> limbImages = computerLimb.GetComponentsInChildren<Image>().Skip(1).ToList();
			List<Image> skillImages = skillsFrame.GetComponentsInChildren<Image>().Skip(2).ToList();

			images = statImages.Concat(limbImages).Concat(skillImages).ToArray();
			texts = woundView.GetComponentsInChildren<TextMeshProUGUI>();
			ecgImage = computerEcg.GetComponent<RawImage>();

			ColorBlock colors = modeToggleButton.colors;
			colors.normalColor = new Color(1.0f, 1.0f, 1.0f);
			colors.highlightedColor = new Color(0.9f, 0.9f, 0.9f);
			colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
			modeToggleButton.colors = colors;

			SetScreenColor(CURPlugin.configFrameIndex.Value);
			SetFrameColor(CURPlugin.configScreenIndex.Value);
			SetTextColor(CURPlugin.configTextIndex.Value, texts, instance);
			SetImageColor(CURPlugin.configImageIndex.Value, images);
		}
	}
}
