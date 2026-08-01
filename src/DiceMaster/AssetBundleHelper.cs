using System.IO;
using System.Reflection;
using BepInEx;
using UnityEngine;

namespace DiceMaster
{
	public static class AssetBundleHelper
	{
		public static bool LoadAsset<T>(string assetName, string bundlePath, out T asset, bool useFile = false) where T : Object
		{
			AssetBundle assetBundle = (useFile ? LoadAssetBundleFromFile(bundlePath) : LoadAssetBundleFromEmbedded(bundlePath));
			asset = (((object)assetBundle != null) ? assetBundle.LoadAsset<T>(assetName) : null);
			return asset != null;
		}

		private static AssetBundle LoadAssetBundleFromFile(string bundlePath)
		{
			string path = Paths.PluginPath + bundlePath;
			if (!File.Exists(path))
			{
				return null;
			}
			return AssetBundle.LoadFromFile(path);
		}

		private static AssetBundle LoadAssetBundleFromEmbedded(string bundlePath)
		{
			Assembly executingAssembly = Assembly.GetExecutingAssembly();
			string name = "DiceMaster." + bundlePath;
			using (Stream stream = executingAssembly.GetManifestResourceStream(name))
			{
				return (stream != null) ? AssetBundle.LoadFromStream(stream) : null;
			}
		}
	}
}
