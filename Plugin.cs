using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace CUResprite
{
	[BepInPlugin("moltenbasalt.curesprite", "Casualties Unknown Resprite", "1.0.0")]
	public class CUPlugin : BaseUnityPlugin
	{
		internal static ManualLogSource log = default!;
		static public Dictionary<string, byte[]> sprites = new Dictionary<string, byte[]>();
		Assembly assembly = Assembly.GetExecutingAssembly();

		private void Awake()
		{
			log = base.Logger;

			string[] files = assembly.GetManifestResourceNames();

			foreach (string file in files)
			{
					string fileName = file.Replace("CUResprite.assets.", string.Empty);

					using (Stream stream = assembly.GetManifestResourceStream(file))
					{
						using (MemoryStream memoryStream = new MemoryStream())
						{
							stream.CopyTo(memoryStream);
							byte[] fileData = memoryStream.ToArray();
							sprites.Add(fileName, fileData);
						}
					}
			}

			Harmony harmony = new Harmony("moltenbasalt.curesprite");
			harmony.PatchAll();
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

				if (CUPlugin.sprites.TryGetValue(nameRes, out byte[] fileData)) ImageConversion.LoadImage(sprite.texture, fileData);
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

					if (CUPlugin.sprites.TryGetValue(nameRes, out byte[] fileData)) ImageConversion.LoadImage(spriteRenderer.sprite.texture, fileData);
				}

				// it's grabber plants or legs
				foreach (LineRenderer lineRenderer in lineRenderers)
				{
					if (lineRenderer.material == null) return;
					if (lineRenderer.material.mainTexture == null) return;

					Texture2D texture = (Texture2D)lineRenderer.material.mainTexture;

					string nameRes = texture.name + "." + texture.width + "." + texture.height;

					if (CUPlugin.sprites.TryGetValue(nameRes, out byte[] fileData)) ImageConversion.LoadImage(texture, fileData);
				}

				// it's ui
				if (image != null)
				{
					if (image.sprite == null) return;

					string nameRes = image.sprite.name + "." + image.sprite.texture.width + "." + image.sprite.texture.height;

					if (CUPlugin.sprites.TryGetValue(nameRes, out byte[] fileData)) ImageConversion.LoadImage(image.sprite.texture, fileData);
				}
			}
		}
	}

	// There's probably a better way of doing this but who cares
	[HarmonyPatch(typeof(WorldGeneration), "InstantiateWorld")]
	public class TrySwapAll
	{
		private static void Postfix()
		{
			var found = Resources.FindObjectsOfTypeAll<Sprite>();

			foreach (Sprite sprite in found) {
				string nameRes = sprite.name + "." + sprite.texture.width + "." + sprite.texture.height;

				if (CUPlugin.sprites.TryGetValue(nameRes, out byte[] fileData)) ImageConversion.LoadImage(sprite.texture, fileData);
			}
		}
	}
}
