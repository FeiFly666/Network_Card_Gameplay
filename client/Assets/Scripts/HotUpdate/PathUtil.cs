using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace Assets.Scripts.HotUpdate
{
    public class PathUtil
    {
        //Unity根目录
        public static readonly string AssetPath = Application.dataPath;
        //只读目录
        public static readonly string ReadPath = Application.streamingAssetsPath;
        //可读写目录
        public static readonly string WritablePath = Application.persistentDataPath;
        //打包资源目录
        public static readonly string BuildResourcesPath = "Assets/BuildResources";
        //资源AB包Build目录
        public static readonly string AssetBundleBuildPath = Application.dataPath + "/../AssetBundleOutput";
        //本地热更文件目录
        public static readonly string LocalFilePath = WritablePath + "/HotUpdate";
        //只读区域文件目录
        public static readonly string ReadOnlyFilePath = ReadPath + "/HotUpdate";
        //本地AB包资源下载目录
        public static readonly string LocalBundleDownloadPath = "http://127.0.0.1:8080";
        //服务器AB包资源下载目录
        public static readonly string ServerBundleDownloadPath = "http://49.233.150.200:8000";

        //热更文件列表名称
        public static string FileListName = "filelist.json";

        public static bool WriteFile(string path, byte[] content)
        {
            string tempPath = path + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(tempPath, content);

                if (File.Exists(path))
                    File.Replace(tempPath, path, null);
                else
                    File.Move(tempPath, path);

                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Debug.LogError($"写文件失败 {path}：{ex.Message}");
                return false;
            }
        }
    }
}
