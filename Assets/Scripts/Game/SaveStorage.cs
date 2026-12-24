using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using XingXian.Core;

namespace XingXian.Game
{
    // ============ 本地磁盘原子存档：临时文件写入 + 备份回退，断电不坏档 ============
    public static class SaveStorage
    {
        public static string SavePath => Path.Combine(Application.persistentDataPath, "xingxian_save_v2.json");
        static string TempPath => SavePath + ".tmp";
        static string BackupPath => SavePath + ".bak";

        public static bool HasSave() => File.Exists(SavePath) || File.Exists(BackupPath);

        public static void Save(ProfileState profile)
        {
            if (profile == null) return;
            try
            {
                var dto = SaveSystem.ToData(profile);
                string json = JsonUtility.ToJson(dto, true);
                string dir = Path.GetDirectoryName(SavePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                File.WriteAllText(TempPath, json);
                if (File.Exists(SavePath))
                {
                    if (File.Exists(BackupPath)) File.Delete(BackupPath);
                    File.Move(SavePath, BackupPath);
                }
                File.Move(TempPath, SavePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveStorage] Save failed: " + e.Message);
            }
        }

        public static bool TryLoad(int seed, out ProfileState profile, out List<string> warnings)
        {
            warnings = new List<string>();
            profile = null;
            foreach (string path in new[] { SavePath, BackupPath })
            {
                if (!File.Exists(path)) continue;
                try
                {
                    string json = File.ReadAllText(path);
                    if (string.IsNullOrWhiteSpace(json)) continue;
                    var dto = JsonUtility.FromJson<SaveData>(json);
                    if (dto == null) continue;
                    profile = SaveSystem.FromData(dto, seed, warnings);
                    // 保底：若读档后仓库空无一物，自动补发救援幼灵
                    if (profile.Roster.Count == 0)
                        profile.InitStarterRoster();
                    return true;
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[SaveStorage] Failed loading {path}: {e.Message}");
                }
            }
            return false;
        }

        public static void DeleteSave()
        {
            try
            {
                if (File.Exists(SavePath)) File.Delete(SavePath);
                if (File.Exists(BackupPath)) File.Delete(BackupPath);
                if (File.Exists(TempPath)) File.Delete(TempPath);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveStorage] Delete failed: " + e.Message);
            }
        }
    }
}
