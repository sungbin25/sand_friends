// 편집 모드 도구: MODE = enable | clear | break | disable
using System.IO; using UnityEngine;
string mode = "MODE";
string p = Path.Combine(Application.persistentDataPath, "save.json");
if (mode == "enable" || mode == "clear") UnityEditor.EditorPrefs.SetBool("SandFriends.SaveDisabled", false);
if (mode == "disable") UnityEditor.EditorPrefs.SetBool("SandFriends.SaveDisabled", true);
if (mode == "clear") foreach (var f in new[] { p, p + ".bak", p + ".tmp" }) if (File.Exists(f)) File.Delete(f);
if (mode == "break") File.WriteAllText(p, "{broken");
return $"{mode}: disabled={UnityEditor.EditorPrefs.GetBool("SandFriends.SaveDisabled", false)} main={File.Exists(p)} bak={File.Exists(p + ".bak")}";
