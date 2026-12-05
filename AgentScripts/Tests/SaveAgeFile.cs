// 편집 모드: 저장 파일을 5시간 전에 저장한 것처럼 바꾸고 기대값으로 복사
using System; using System.IO; using UnityEngine; using SandFriends;
string path = Path.Combine(Application.persistentDataPath, "save.json");
var d = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
d.savedUtcTicks = DateTime.UtcNow.AddHours(-5).Ticks;
string json = JsonUtility.ToJson(d);
File.WriteAllText(path, json);
File.WriteAllText("Temp/save_expect.json", json);
return $"sand={d.sand} furn={d.furniture.Count} inv={d.inventory.Count} gifts={d.gifts.Count} dust={d.dust} wall={d.wall} floor={d.floor} chars={d.characters.Count}";
