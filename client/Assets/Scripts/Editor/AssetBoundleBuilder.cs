using Assets.Scripts.HotUpdate;
using Assets.Scripts.UI;
using Codice.Client.BaseCommands.WkStatus.Printers;
using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
public class FileListStruct
{
    public int schemaVersion;
    public int resourceVersion;

    public string platform;

    public Dictionary<string, AssetBundleInfo> bundles;
    public Dictionary<string, string> assets;

}

public class AssetBundleInfo
{
    public long size;
    public string sha256;
    public string[] dependencies;
}

public class AssetBoundleBuilder : Editor
{
    private static int SchemaVersion = 2;
    private static int ResourceVersion = 1;
    private const string UiPath = "Assets/BuildResources/UI/UIStartPanel.prefab";
    private const string ConfigPath = "Assets/BuildResources/Config/SpecialEffectInfos.json";

    private static readonly string[] AotDllNames =
    {
        "Common.dll",
        "DOTween.dll",
        "System.Core.dll",
        "UnityEngine.CoreModule.dll",
        "mscorlib.dll",
    };

    [MenuItem("Tools/Hot Update/Build AssetBundles/Windows64")]
    static void BuildWindowsPlatform()
    {
        Build(BuildTarget.StandaloneWindows64);
    }
    [MenuItem("Tools/Hot Update/Build AssetBundles/Android")]
    static void BuildAndroidPlatform()
    {
        Build(BuildTarget.Android);
    }
    [MenuItem("Tools/Hot Update/Build AssetBundles/All")]
    static void BuildActivePlatform()
    {
        BuildWindowsPlatform();
        BuildAndroidPlatform();
    }
    static void Build(BuildTarget target)
    {
        string platform = ""; 
        switch (target)
        {
            case BuildTarget.StandaloneWindows64:
                platform = "windows64";
                break;
            case BuildTarget.Android:
                platform = "android";
                break;
            default:
                throw new NotSupportedException($"当前目标平台未配置：{target}");
        }

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(UiPath);

        if (AssetDatabase.LoadAssetAtPath<TextAsset>(ConfigPath) == null)
            throw new InvalidOperationException($"找不到展示配置：{ConfigPath}");

        CopyHotUpdateDll(target);
        CopyAotDll(target);

        var builds = CollectBundles();

        string root = PathUtil.AssetBundleBuildPath;
        //build目录
        string buildDir = Path.Combine(root, "build", platform);
        //发布目录
        string publishDir = Path.Combine(root, "publish", platform);
        string bundlesDir = Path.Combine(publishDir, "bundles");
        //创建指定目录
        Directory.CreateDirectory(buildDir);

        // LZ4 分块压缩,启用严格模式，构建报告错误时将本次构建判为失败。
        var options = BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode;
        var manifest = BuildPipeline.BuildAssetBundles(buildDir, builds, options, target);
        if (manifest == null)
            throw new InvalidOperationException($"AssetBundle 构建失败：{target}");

        Directory.CreateDirectory(bundlesDir);
        var bundles = new Dictionary<string, AssetBundleInfo>(StringComparer.Ordinal); //key:逻辑包名，value:该包的元数据。
        var assets = new Dictionary<string, string>(StringComparer.Ordinal);  //key: 加载名, value:AB包名

        foreach (var build in builds)
        {
            string bundleName = build.assetBundleName;
            string sourcePath = Path.Combine(buildDir, bundleName); // 拼出 Unity 刚生成的原始 AB 路径。
            long size;
            string sha256;

            using (var stream = File.OpenRead(sourcePath)) //只读方式打开 AB
            using (var hash = SHA256.Create()) //创建 SHA-256 计算器
            {
                size = stream.Length;
                sha256 = BitConverter.ToString(hash.ComputeHash(stream)) // 哈希字节转成 AA-BB - CC 形式的字符串
                    .Replace("-", "").ToLowerInvariant(); // 去掉连字符、转小写，得到 64 个十六进制字符
            }

            string fileName = $"{Path.GetFileNameWithoutExtension(bundleName)}_{sha256}.ab"; // 去掉原来的 .ab，在文件名末尾加上哈希，再补回 .ab。
            string destination = Path.Combine(bundlesDir, fileName);
            if (!File.Exists(destination)) //缺文件时复制
            {
                string tempBundle = destination + ".tmp";
                File.Copy(sourcePath, tempBundle, overwrite: true);
                File.Move(tempBundle, destination);
            }

            bundles.Add(bundleName, new AssetBundleInfo
            {
                size = size,
                sha256 = sha256,
                dependencies = manifest.GetDirectDependencies(bundleName)
            });

            foreach (string address in build.addressableNames ?? Array.Empty<string>())
                assets.Add(address, bundleName);
        }

        FileListStruct fileList = new FileListStruct{ 
            schemaVersion = SchemaVersion, 
            resourceVersion = ResourceVersion, 
            platform = platform, 
            bundles = bundles, 
            assets = assets 
        };

        string fileListPath = Path.Combine(publishDir, PathUtil.FileListName);
        string tempFileList = fileListPath + ".tmp";
        File.WriteAllText(tempFileList, JsonConvert.SerializeObject(fileList, Formatting.Indented), Encoding.UTF8);

        if (File.Exists(fileListPath))
            File.Replace(tempFileList, fileListPath, null);
        else
            File.Move(tempFileList, fileListPath);

        //ExportReadOnlyResources(fileList, publishDir);

        Debug.Log($"AssetBundle 构建完成：{fileListPath}");
    }
    static AssetBundleBuild[] CollectBundles()
    {
        var builds = new List<AssetBundleBuild>();
        var bundleNames = new HashSet<string>(StringComparer.Ordinal);
        var addresses = new HashSet<string>(StringComparer.Ordinal);

        //UI资源打包
        foreach(var path in FindAssetPaths("UI/Window", "t:Prefab", ".prefab"))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null || prefab.GetComponent<UIWindow>() == null)
                continue;

            string name = Path.GetFileNameWithoutExtension(path);
            string address = $"UI/Window/{prefab.name}";
            string bundleName = GetUIWindowBundleName(name);

            if(!addresses.Add(address))
                throw new InvalidOperationException($"UI 加载地址重复：{address}，文件：{path}");
            if(!bundleNames.Add(bundleName))
                throw new InvalidOperationException($"UI 包名重复：{bundleName}，文件：{path}");

            builds.Add(new AssetBundleBuild
            {
                assetBundleName = bundleName,
                assetNames = new string[] { path },
                addressableNames = new string[] { address },
            });
        }

        //ScriptableObject资源打包
        string[] soPaths = FindAssetPaths("SO", "t:Object", ".asset").Where(path => AssetDatabase.LoadAssetAtPath<ScriptableObject>(path) != null).ToArray();

        if (soPaths.Length > 0)
        {
            string[] soAddresses = soPaths
                .Select(path => $"SO/{Path.GetFileNameWithoutExtension(path)}")
                .ToArray();

            foreach (string address in soAddresses)
            {
                if (!addresses.Add(address))
                    throw new InvalidOperationException($"SO 加载地址重复：{address}");
            }

            builds.Add(new AssetBundleBuild
            {
                assetBundleName = "so_visual.ab",
                assetNames = soPaths,
                addressableNames = soAddresses
            });
        }
        
        //配置资源打包
        string[] configPaths = FindAssetPaths("Config", "t:TextAsset", ".json");
        if(configPaths.Length > 0)
        {
            var configAddress = new string[configPaths.Length];
            for(int i = 0; i<configPaths.Length; i++)
            {
                string name = Path.GetFileNameWithoutExtension(configPaths[i]);
                string address = $"Config/{name}";

                if (!addresses.Add(address))
                    throw new InvalidOperationException($"配置资源地址加载重复：{address}，文件：{configPaths[i]}");

                configAddress[i] = address;
            }

            builds.Add(new AssetBundleBuild
            {
                assetBundleName = "config_display.ab",
                assetNames = configPaths,
                addressableNames = configAddress
            }); ;
        }

        //UI子资源打包
        string itemRoot = $"{PathUtil.BuildResourcesPath}/UI/Item";
        string[] itemFolders = AssetDatabase.IsValidFolder(itemRoot) ? AssetDatabase.GetSubFolders(itemRoot) : Array.Empty<string>();

        foreach (string folder in itemFolders.OrderBy(path => path, StringComparer.Ordinal))
        {
            string branch = Path.GetFileName(folder);
            string[] itemPaths = FindAssetPaths($"UI/Item/{branch}", "t:Prefab", ".prefab");
            if (itemPaths.Length == 0)
                continue;

            string bundleName = GetUIWindowBundleName($"ui_item_{branch}");
            if (!bundleNames.Add(bundleName))
                throw new InvalidOperationException($"UI Item 包名重复：{bundleName}");

            var itemAddresses = new string[itemPaths.Length];
            for (int i = 0; i < itemPaths.Length; i++)
            {
                string relativePath = itemPaths[i].Substring(PathUtil.BuildResourcesPath.Length + 1);
                string address = Path.ChangeExtension(relativePath, null);

                if (!addresses.Add(address))
                    throw new InvalidOperationException($"UI Item 地址重复：{address}");

                itemAddresses[i] = address;
            }

            builds.Add(new AssetBundleBuild
            {
                assetBundleName = bundleName,
                assetNames = itemPaths,
                addressableNames = itemAddresses
            });
        }
        //Prefab资源打包
        string prefabRoot = $"{PathUtil.BuildResourcesPath}/Prefabs";
        string[] prefabFolders = AssetDatabase.IsValidFolder(prefabRoot) ? AssetDatabase.GetSubFolders(prefabRoot) : Array.Empty<string>();

        foreach(var folder in prefabFolders.OrderBy(path => path, StringComparer.Ordinal))
        {
            string branch = Path.GetFileName(folder);
            string[] prefabPaths = FindAssetPaths($"Prefabs/{branch}", "t:Prefab", ".prefab");

            if (prefabPaths.Length == 0) continue;
            string bundleName = $"prefab_{branch.ToLowerInvariant()}.ab";

            if(!bundleNames.Add(bundleName))
                throw new InvalidOperationException($"Prefab 包名重复：{bundleName}");

            var prefabAddresses = new string[prefabPaths.Length];
            for (int i = 0; i < prefabPaths.Length; i++)
            {
                string relativePath = prefabPaths[i].Substring(PathUtil.BuildResourcesPath.Length + 1);
                string address = Path.ChangeExtension(relativePath, null);

                if (!addresses.Add(address))
                    throw new InvalidOperationException($"Prefab 地址重复：{address}");

                prefabAddresses[i] = address;
            }
            builds.Add(new AssetBundleBuild
            {
                assetBundleName = bundleName,
                assetNames = prefabPaths,
                addressableNames = prefabAddresses
            });
        }

        //UI资源 + 动画资源打包
        var artGroups = new[]
        {
            (
                bundleName: "art_font.ab",
                paths: FindAssetPaths("Art/Font", "t:Object", ".asset")
                    .Concat(FindAssetPaths("Art/Font", "t:Font", ".ttf"))
                    .ToArray()
            ),
            (
                bundleName: "art_pictures.ab",
                paths: FindAssetPaths("Art/Pictures", "t:Texture2D", ".png")
            ),
            (
                bundleName: "art_animation.ab",
                paths: FindAssetPaths("Animation", "t:AnimationClip", ".anim")
                    .Concat(FindAssetPaths("Animation", "t:AnimatorController", ".controller"))
                    .ToArray()
            )

        };

        foreach (var group in artGroups)
        {
            if (group.paths.Length == 0)
                continue;

            if (!bundleNames.Add(group.bundleName))
                throw new InvalidOperationException($"Art 包名重复：{group.bundleName}");

            var artAddresses = new string[group.paths.Length];

            for (int i = 0; i < group.paths.Length; i++)
            {
                string relativePath = group.paths[i]
                    .Substring(PathUtil.BuildResourcesPath.Length + 1);

                string address = Path.ChangeExtension(relativePath, null);

                if (!addresses.Add(address))
                    throw new InvalidOperationException($"Art 地址重复：{address}");

                artAddresses[i] = address;
            }

            builds.Add(new AssetBundleBuild
            {
                assetBundleName = group.bundleName,
                assetNames = group.paths,
                //addressableNames = artAddresses
            });
        }

        //场景资源打包
        foreach (string path in FindAssetPaths("Scene", "t:Scene", ".unity"))
        {
            string sceneName = Path.GetFileNameWithoutExtension(path);
            string address = $"Scene/{sceneName}";

            string stem = Regex.Replace(sceneName, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant();
            string bundleName = $"scene_{stem}.ab";

            if (!addresses.Add(address))
                throw new InvalidOperationException($"场景地址重复：{address}");

            if (!bundleNames.Add(bundleName))
                throw new InvalidOperationException($"场景包名重复：{bundleName}");

            builds.Add(new AssetBundleBuild
            {
                assetBundleName = bundleName,
                assetNames = new[] { path },
                addressableNames = new[] { address }
            });
        }

        //UI热更DLL
        string dllPath = $"{PathUtil.BuildResourcesPath}/Code/Game.UIHotUpdate.dll.bytes";

        builds.Add(new AssetBundleBuild
        {
            assetBundleName = "code_hotupdate.ab",
            assetNames = new[] { dllPath },
            addressableNames = new[] { "Code/Game.UIHotUpdate.dll" }
        });

        //AOT DLL
        string[] aotPaths = AotDllNames.Select(name => $"{PathUtil.BuildResourcesPath}/AOT/{name}.bytes").ToArray();
        string[] aotAddresses = AotDllNames.Select(name => $"AOT/{name}").ToArray();

        builds.Add(new AssetBundleBuild
        {
            assetBundleName = "aot_metadata.ab",
            assetNames = aotPaths,
            addressableNames = aotAddresses
        });

        if (builds.Count == 0)
        throw new InvalidOperationException("BuildResources 下没有找到可打包资源。");

        return builds.ToArray();
    }
    private static string[] FindAssetPaths(string subfolder, string filter, string extension)
    {
        string folder = $"{PathUtil.BuildResourcesPath}/{subfolder}";
        if (!AssetDatabase.IsValidFolder(folder))
            return Array.Empty<string>();

        return AssetDatabase.FindAssets(filter, new[] { folder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(path => path.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();
    }
    //看不懂，AI写的
    static string GetUIWindowBundleName(string name)
    {
        string stem = Regex.Replace(name, "([A-Z])([A-Z][a-z])", "$1_$2");
        stem = Regex.Replace(stem, "([a-z0-9])([A-Z])", "$1_$2");
        stem = Regex.Replace(stem.ToLowerInvariant(), "[^a-z0-9_]+", "_").Trim('_');

        if (stem.Length == 0)
            throw new InvalidOperationException($"无法从窗口文件名生成包名：{name}");

        if (!stem.StartsWith("ui_", StringComparison.Ordinal))
            stem = $"ui_{stem}";

        return stem + ".ab";
    }
    static void CopyHotUpdateDll(BuildTarget target)
    {
        string dllName = "Game.UIHotUpdate.dll";

        string sourcePath = Path.Combine(Application.dataPath, "..", "Library", "HybridCLR", "HotUpdateDlls", target.ToString(), dllName);

        if (!File.Exists(sourcePath))
            throw new FileNotFoundException($"没编译 {target} 的热更 DLL", sourcePath);

        string directory = $"{PathUtil.BuildResourcesPath}/Code";
        Directory.CreateDirectory(directory);

        string destination = $"{directory}/{dllName}.bytes";
        File.Copy(sourcePath, destination, overwrite: true);

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
    }
    static void CopyAotDll(BuildTarget target)
    {
        string sourceDirectory = Path.Combine(Application.dataPath, "..","Library", "HybridCLR", "AssembliesPostIl2CppStrip", target.ToString());
        string directory = $"{PathUtil.BuildResourcesPath}/AOT";

        Directory.CreateDirectory(directory);

        foreach (string dllName in AotDllNames)
        {
            string sourcePath = Path.Combine(sourceDirectory, dllName);

            if (!File.Exists(sourcePath))
                throw new FileNotFoundException( $"先执行 {target} 的 HybridCLR/Generate/All", sourcePath);

            string destination = $"{directory}/{dllName}.bytes";
            File.Copy(sourcePath, destination, overwrite: true);
        }

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
    }


    [MenuItem("Tools/Hot Update/Export ReadOnly Resources/Windows")]
    public static void ExportReadOnlyWindows()
    {
        ExportReadOnlyResources("windows64");
    }
    [MenuItem("Tools/Hot Update/Export ReadOnly Resources/Android")]
    static void ExportReadOnlyAndroid()
    {
        ExportReadOnlyResources("android");
    }
    [MenuItem("Tools/Hot Update/Export ReadOnly Resources/All")]
    static void ExportReadOnlyAll()
    {
        ExportReadOnlyWindows();
        ExportReadOnlyAndroid();
    }

    static void ExportReadOnlyResources(string platform)
    {
        string publishDir = Path.Combine(PathUtil.AssetBundleBuildPath, "publish", platform);
        string fileListPath = Path.Combine(publishDir, PathUtil.FileListName);

        var fileList = JsonConvert.DeserializeObject<FileListStruct>(File.ReadAllText(fileListPath));

        ExportReadOnlyResources(fileList, publishDir);
    }

    /// <summary>
    /// 写入内置文件
    /// </summary>
    static void ExportReadOnlyResources(FileListStruct fileList, string publishDir)
    {
        AssetDatabase.ReleaseCachedFileHandles();

        var readOnlyFileList = new FileListStruct
        {
            schemaVersion = fileList.schemaVersion,
            resourceVersion = fileList.resourceVersion,
            platform = fileList.platform,
            bundles = new Dictionary<string, AssetBundleInfo>(StringComparer.Ordinal),
            assets = new Dictionary<string, string>(StringComparer.Ordinal)
        };
        var pendingBundles = new Stack<string>();
        pendingBundles.Push("ui_item_share.ab");

        while (pendingBundles.Count > 0)
        {
            string bundleName = pendingBundles.Pop();

            if (readOnlyFileList.bundles.ContainsKey(bundleName))
                continue;

            AssetBundleInfo info = fileList.bundles[bundleName];
            readOnlyFileList.bundles.Add(bundleName, info);

            foreach (string dependency in info.dependencies ?? Array.Empty<string>())
            {
                pendingBundles.Push(dependency);
            }
        }

        foreach (var asset in fileList.assets)
        {
            if (readOnlyFileList.bundles.ContainsKey(asset.Value))
                readOnlyFileList.assets.Add(asset.Key, asset.Value);
        }

        string outputDir = Path.Combine(PathUtil.ReadOnlyFilePath, fileList.platform);
        string bundlesDir = Path.Combine(outputDir, "bundles");
        Directory.CreateDirectory(bundlesDir);

        var keepFiles = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entry in readOnlyFileList.bundles)
        {
            string fileName =
                $"{Path.GetFileNameWithoutExtension(entry.Key)}_{entry.Value.sha256}.ab";

            string source = Path.Combine(publishDir, "bundles", fileName);
            string destination = Path.Combine(bundlesDir, fileName);

            if (!File.Exists(destination))
            {
                if (!PathUtil.WriteFile(destination, File.ReadAllBytes(source)))
                    throw new IOException($"写入内置包失败：{destination}");
            }

            keepFiles.Add(fileName);
        }

        string json = JsonConvert.SerializeObject(readOnlyFileList, Formatting.Indented);
        string fileListPath = Path.Combine(outputDir, PathUtil.FileListName);

        if (!PathUtil.WriteFile(fileListPath, Encoding.UTF8.GetBytes(json)))
            throw new IOException($"写入内置清单失败：{fileListPath}");

        foreach (string oldFile in Directory.GetFiles(bundlesDir, "*.ab"))
        {
            if (keepFiles.Contains(Path.GetFileName(oldFile)))
                continue;

            File.Delete(oldFile);
            File.Delete(oldFile + ".meta");
        }
        AssetDatabase.Refresh();
        Debug.Log($"内置资源导出完成：{fileListPath}");
    }
}
