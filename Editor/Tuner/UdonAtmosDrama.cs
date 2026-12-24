#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace neunOrchid.udonAtmos.Editor
{
    public partial class UdonAtmosTuner
    {
        private const string DramaJsonPath = "Assets/neunOrchid/udonAtmos/Generated/UdonAtmos_Drama.json";

        [Serializable]
        private class DramaKey
        {
            public string name = "Event";
            public float hour = 12.0f;
            public float sunAzimuth = 35.0f;
            public float clouds = 0.48f;
            public float rain = 0.0f;
            public float wetness = 0.0f;
            public float windAngle = 45.0f;
            public float windSpeed = 1.0f;
            public float cloudScale = 1.6f;
            public float cloudSoftness = 0.22f;
            public float cloudLightStrength = 0.9f;
        }

        [Serializable]
        private class DramaDay
        {
            public string name = "Day 1";
            public float durationSeconds = 120.0f;
            public List<DramaKey> keys = new List<DramaKey>();
        }

        [Serializable]
        private class DramaTableData
        {
            public bool loop = true;
            public List<DramaDay> days = new List<DramaDay>();
        }

        private DramaTableData _drama = new DramaTableData();
        private bool _dramaPlaying = false;
        private int _selectedDayIndex = 0;
        private int _selectedKeyIndex = -1;

        private void EnsureDramaInitialized()
        {
            if (_drama == null) _drama = new DramaTableData();
            if (_drama.days == null) _drama.days = new List<DramaDay>();
            if (_drama.days.Count == 0)
            {
                _drama.days.Add(new DramaDay { name = "Day 1", durationSeconds = 120f });
            }
            _selectedDayIndex = Mathf.Clamp(_selectedDayIndex, 0, _drama.days.Count - 1);
        }

        private void StopDramaPlayback()
        {
            _dramaPlaying = false;
        }

        private bool UpdateDrama(float dt)
        {
            EnsureDramaInitialized();
            if (!_dramaPlaying) return false;
            TickDrama(dt);
            return true;
        }

        private void DrawDramaTable()
        {
            EnsureDramaInitialized();
            bool dirty = false;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                // 标题栏 + 循环开关
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(T("Drama 24h Timeline", "24時間タイムライン", "Drama 24h 时间轴"), _sectionHeaderStyle);
                    EditorGUI.BeginChangeCheck();
                    _drama.loop = GUILayout.Toggle(_drama.loop, T("Loop", "ループ", "循环"), GUILayout.Width(54));
                    if (EditorGUI.EndChangeCheck()) dirty = true;
                }

                EditorGUILayout.Space(3);

                // 多天标签栏
                using (new EditorGUILayout.HorizontalScope())
                {
                    for (int d = 0; d < _drama.days.Count; d++)
                    {
                        bool isSel = d == _selectedDayIndex;
                        GUI.backgroundColor = isSel ? GoldAccent : Color.white;
                        if (GUILayout.Button($"D{d + 1}", _miniBtnStyle, GUILayout.Height(20), GUILayout.MinWidth(28)))
                        {
                            _selectedDayIndex = d;
                            _selectedKeyIndex = -1;
                            EvaluateTimeline(_selectedDayIndex, _hour);
                        }
                    }
                    GUI.backgroundColor = Color.white;

                    if (GUILayout.Button("+", _miniBtnStyle, GUILayout.Width(22), GUILayout.Height(20)))
                    {
                        int nextNum = _drama.days.Count + 1;
                        _drama.days.Add(new DramaDay { name = $"Day {nextNum}", durationSeconds = 120f });
                        _selectedDayIndex = _drama.days.Count - 1;
                        _selectedKeyIndex = -1;
                        dirty = true;
                    }

                    GUI.enabled = _drama.days.Count > 1;
                    if (GUILayout.Button("-", _miniBtnStyle, GUILayout.Width(22), GUILayout.Height(20)))
                    {
                        _drama.days.RemoveAt(_selectedDayIndex);
                        _selectedDayIndex = Mathf.Clamp(_selectedDayIndex, 0, _drama.days.Count - 1);
                        _selectedKeyIndex = -1;
                        dirty = true;
                    }
                    GUI.enabled = true;
                }

                EditorGUILayout.Space(4);

                DramaDay curDay = _drama.days[_selectedDayIndex];
                if (curDay.keys == null) curDay.keys = new List<DramaKey>();

                // 当天总时长 + 播放控制 + 记录当前时间点
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(T("Day Sec", "1日(秒)", "当天总秒数"), EditorStyles.miniLabel, GUILayout.Width(64));
                    EditorGUI.BeginChangeCheck();
                    curDay.durationSeconds = Mathf.Max(5f, EditorGUILayout.FloatField(curDay.durationSeconds, _valueBoxStyle, GUILayout.Width(52)));
                    if (EditorGUI.EndChangeCheck()) dirty = true;

                    GUILayout.FlexibleSpace();

                    if (GUILayout.Button(T("+ Key @ Now", "+ 現在時刻に追加", "+ 记录到当前时间"), _btnStyle, GUILayout.Height(22)))
                    {
                        AddCurrentSnapshotToSelectedDay();
                        dirty = true;
                    }

                    string playLabel = _dramaPlaying ? T("❚❚ Pause", "❚❚ 停止", "❚❚ 暂停") : T("▶ Play", "▶ 再生", "▶ 播放");
                    if (GUILayout.Button(playLabel, _btnStyle, GUILayout.Width(72), GUILayout.Height(22)))
                    {
                        _dramaPlaying = !_dramaPlaying;
                        if (_dramaPlaying)
                            EvaluateTimeline(_selectedDayIndex, _hour);
                    }
                }

                EditorGUILayout.Space(5);

                // 横向 24 小时时间轴
                DrawHorizontalTimelineBar(curDay);

                EditorGUILayout.Space(4);

                // 选中节点的快捷编辑栏
                if (_selectedKeyIndex >= 0 && _selectedKeyIndex < curDay.keys.Count)
                {
                    DramaKey sel = curDay.keys[_selectedKeyIndex];
                    using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                    {
                        EditorGUI.BeginChangeCheck();
                        sel.name = EditorGUILayout.TextField(sel.name, GUILayout.MinWidth(60));
                        float nextHour = Mathf.Clamp(EditorGUILayout.FloatField(sel.hour, _valueBoxStyle, GUILayout.Width(44)), 0f, 24f);
                        if (EditorGUI.EndChangeCheck())
                        {
                            sel.hour = nextHour;
                            SortDayKeys(curDay, sel);
                            _hour = sel.hour;
                            EvaluateTimeline(_selectedDayIndex, _hour);
                            dirty = true;
                        }

                        if (GUILayout.Button(T("Update", "上書", "覆盖"), _miniBtnStyle, GUILayout.Width(42)))
                        {
                            CaptureCurrentIntoKey(sel);
                            SortDayKeys(curDay, sel);
                            dirty = true;
                        }

                        if (GUILayout.Button("×", _miniBtnStyle, GUILayout.Width(22)))
                        {
                            curDay.keys.RemoveAt(_selectedKeyIndex);
                            _selectedKeyIndex = -1;
                            dirty = true;
                        }
                    }
                }

                // 当天事件列表（按时间排序）
                if (curDay.keys.Count == 0)
                {
                    EditorGUILayout.LabelField(
                        T("No events on this day. Scrub time & click '+ Key @ Now'.",
                          "この日のキーがありません。時刻を合わせて追加してください。",
                          "当天暂无事件。调好时间与参数后点「+ 记录到当前时间」。"),
                        EditorStyles.miniLabel);
                }
                else
                {
                    for (int i = 0; i < curDay.keys.Count; i++)
                    {
                        DramaKey k = curDay.keys[i];
                        bool isSel = i == _selectedKeyIndex;
                        if (isSel)
                            GUI.backgroundColor = new Color(GoldAccent.r, GoldAccent.g, GoldAccent.b, 0.35f);

                        using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                        {
                            GUI.backgroundColor = Color.white;
                            EditorGUILayout.LabelField(FormatHour(k.hour), EditorStyles.miniLabel, GUILayout.Width(38));
                            EditorGUILayout.LabelField(k.name, EditorStyles.miniLabel, GUILayout.MinWidth(50));
                            EditorGUILayout.LabelField($"W:{k.windSpeed:F1} C:{k.clouds:F2}", EditorStyles.miniLabel, GUILayout.Width(76));

                            if (GUILayout.Button(T("Go", "移動", "跳至"), _miniBtnStyle, GUILayout.Width(36)))
                            {
                                _dramaPlaying = false;
                                _selectedKeyIndex = i;
                                _hour = k.hour;
                                ApplyDramaKey(k);
                            }

                            if (GUILayout.Button("×", _miniBtnStyle, GUILayout.Width(20)))
                            {
                                curDay.keys.RemoveAt(i);
                                if (_selectedKeyIndex == i) _selectedKeyIndex = -1;
                                else if (_selectedKeyIndex > i) _selectedKeyIndex--;
                                dirty = true;
                                break;
                            }
                        }
                        GUI.backgroundColor = Color.white;
                    }
                }

                // 底部状态读数
                EditorGUILayout.LabelField(
                    $"Day {_selectedDayIndex + 1}/{_drama.days.Count}  ·  {FormatHour(_hour)}  ·  {curDay.durationSeconds:F0}s/day",
                    EditorStyles.miniLabel);
            }

            if (dirty) SaveDramaTable();
        }

        private void DrawHorizontalTimelineBar(DramaDay day)
        {
            Rect barRect = GUILayoutUtility.GetRect(1f, 32f, GUILayout.ExpandWidth(true));
            Rect trackRect = new Rect(barRect.x + 6f, barRect.y + 4f, Mathf.Max(40f, barRect.width - 12f), 16f);

            int controlID = GUIUtility.GetControlID(FocusType.Passive, trackRect);
            Event e = Event.current;

            if (e.type == EventType.MouseDown && trackRect.Contains(e.mousePosition) && e.button == 0)
            {
                GUIUtility.hotControl = controlID;
                _dramaPlaying = false;

                // 优先检测是否点中了某个事件节点
                int hitIdx = -1;
                float bestDist = 7f;
                for (int i = 0; i < day.keys.Count; i++)
                {
                    float kx = trackRect.x + Mathf.Clamp01(day.keys[i].hour / 24f) * trackRect.width;
                    float dist = Mathf.Abs(e.mousePosition.x - kx);
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        hitIdx = i;
                    }
                }

                if (hitIdx >= 0)
                {
                    _selectedKeyIndex = hitIdx;
                    _hour = day.keys[hitIdx].hour;
                    ApplyDramaKey(day.keys[hitIdx]);
                }
                else
                {
                    _selectedKeyIndex = -1;
                    float t = Mathf.Clamp01((e.mousePosition.x - trackRect.x) / trackRect.width);
                    _hour = t * 24f;
                    EvaluateTimeline(_selectedDayIndex, _hour);
                }

                Repaint();
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && GUIUtility.hotControl == controlID)
            {
                float t = Mathf.Clamp01((e.mousePosition.x - trackRect.x) / trackRect.width);
                _hour = t * 24f;
                EvaluateTimeline(_selectedDayIndex, _hour);
                Repaint();
                e.Use();
            }
            else if (e.type == EventType.MouseUp && GUIUtility.hotControl == controlID)
            {
                GUIUtility.hotControl = 0;
                e.Use();
            }

            if (e.type == EventType.Repaint)
            {
                // 背景轨道
                EditorGUI.DrawRect(trackRect, new Color(0.12f, 0.12f, 0.14f, 1f));

                // 昼夜参考色带（06:00~18:00 略亮）
                float dayStart = trackRect.x + (6f / 24f) * trackRect.width;
                float dayWidth = (12f / 24f) * trackRect.width;
                EditorGUI.DrawRect(new Rect(dayStart, trackRect.y, dayWidth, trackRect.height), new Color(0.24f, 0.22f, 0.18f, 0.45f));

                // 6 小时主刻度线与标签
                for (int h = 0; h <= 24; h += 6)
                {
                    float x = trackRect.x + (h / 24f) * trackRect.width;
                    EditorGUI.DrawRect(new Rect(x, trackRect.y, 1f, trackRect.height), new Color(1f, 1f, 1f, 0.18f));
                    Rect lbl = new Rect(x - 10f, trackRect.yMax + 1f, 22f, 12f);
                    GUI.Label(lbl, $"{h:00}", EditorStyles.miniLabel);
                }

                // 事件节点标记
                for (int i = 0; i < day.keys.Count; i++)
                {
                    float x = trackRect.x + Mathf.Clamp01(day.keys[i].hour / 24f) * trackRect.width;
                    bool isSel = i == _selectedKeyIndex;
                    Color col = isSel ? new Color(1f, 0.92f, 0.55f, 1f) : GoldAccent;
                    float w = isSel ? 5f : 3f;
                    EditorGUI.DrawRect(new Rect(x - w * 0.5f, trackRect.y + 2f, w, trackRect.height - 4f), col);
                }

                // 当前播放头（_hour）
                float playX = trackRect.x + Mathf.Clamp01(_hour / 24f) * trackRect.width;
                EditorGUI.DrawRect(new Rect(playX - 1f, trackRect.y - 2f, 2f, trackRect.height + 4f), new Color(1f, 0.38f, 0.32f, 0.95f));
            }
        }

        private void AddCurrentSnapshotToSelectedDay()
        {
            DramaDay day = _drama.days[_selectedDayIndex];
            var key = new DramaKey();
            CaptureCurrentIntoKey(key);
            key.name = FormatHour(_hour);
            day.keys.Add(key);
            SortDayKeys(day, key);
        }

        private void CaptureCurrentIntoKey(DramaKey key)
        {
            key.hour = Mathf.Clamp(_hour, 0f, 24f);
            key.sunAzimuth = _sunAzimuth;
            key.clouds = _clouds;
            key.rain = _rain;
            key.wetness = _wetness;
            key.windAngle = _windAngle;
            key.windSpeed = _windSpeed;
            key.cloudScale = _skyMat != null ? _skyMat.GetFloat("_CloudScale") : 1.6f;
            key.cloudSoftness = _skyMat != null ? _skyMat.GetFloat("_CloudSoftness") : 0.22f;
            key.cloudLightStrength = _skyMat != null ? _skyMat.GetFloat("_CloudLightStrength") : 0.9f;
        }

        private void SortDayKeys(DramaDay day, DramaKey focusKey = null)
        {
            day.keys.Sort((a, b) => a.hour.CompareTo(b.hour));
            if (focusKey != null)
                _selectedKeyIndex = day.keys.IndexOf(focusKey);
        }

        private void ApplyDramaKey(DramaKey k)
        {
            _hour = k.hour;
            _sunAzimuth = k.sunAzimuth;
            _clouds = k.clouds;
            _rain = k.rain;
            _wetness = k.wetness;
            _windAngle = k.windAngle;
            _windSpeed = k.windSpeed;
            ApplyCloudMaterial(k.cloudScale, k.cloudSoftness, k.cloudLightStrength);
            ApplyGlobals();
        }

        private void TickDrama(float dt)
        {
            DramaDay day = _drama.days[_selectedDayIndex];
            float hoursPerSec = 24f / Mathf.Max(1f, day.durationSeconds);
            _hour += dt * hoursPerSec;

            if (_hour >= 24f)
            {
                if (_selectedDayIndex + 1 < _drama.days.Count)
                {
                    _hour -= 24f;
                    _selectedDayIndex++;
                    _selectedKeyIndex = -1;
                }
                else if (_drama.loop)
                {
                    _hour -= 24f;
                    _selectedDayIndex = 0;
                    _selectedKeyIndex = -1;
                }
                else
                {
                    _hour = 24f;
                    _dramaPlaying = false;
                }
            }

            EvaluateTimeline(_selectedDayIndex, _hour);
        }

        private void EvaluateTimeline(int dayIdx, float hour)
        {
            if (_drama.days.Count == 0) return;

            // 将所有天的节点展开为全局连续时间点（单位：小时），便于跨天平滑插值
            float totalHours = _drama.days.Count * 24f;
            float curGlobalH = dayIdx * 24f + Mathf.Clamp(hour, 0f, 24f);

            DramaKey prevKey = null;
            float prevH = 0f;
            DramaKey nextKey = null;
            float nextH = 0f;

            DramaKey firstKey = null;
            float firstH = 0f;
            DramaKey lastKey = null;
            float lastH = 0f;

            for (int d = 0; d < _drama.days.Count; d++)
            {
                var keys = _drama.days[d].keys;
                if (keys == null) continue;
                for (int i = 0; i < keys.Count; i++)
                {
                    float gh = d * 24f + keys[i].hour;
                    if (firstKey == null || gh < firstH) { firstKey = keys[i]; firstH = gh; }
                    if (lastKey == null || gh > lastH) { lastKey = keys[i]; lastH = gh; }

                    if (gh <= curGlobalH && (prevKey == null || gh >= prevH))
                    {
                        prevKey = keys[i];
                        prevH = gh;
                    }
                    if (gh > curGlobalH && (nextKey == null || gh < nextH))
                    {
                        nextKey = keys[i];
                        nextH = gh;
                    }
                }
            }

            if (firstKey == null)
            {
                ApplyGlobals();
                return;
            }

            if (firstKey == lastKey)
            {
                ApplyInterpolated(firstKey, firstKey, 0f);
                return;
            }

            if (prevKey == null)
            {
                if (_drama.loop)
                {
                    prevKey = lastKey;
                    prevH = lastH - totalHours;
                }
                else
                {
                    ApplyInterpolated(firstKey, firstKey, 0f);
                    return;
                }
            }

            if (nextKey == null)
            {
                if (_drama.loop)
                {
                    nextKey = firstKey;
                    nextH = firstH + totalHours;
                }
                else
                {
                    ApplyInterpolated(lastKey, lastKey, 0f);
                    return;
                }
            }

            float span = Mathf.Max(0.0001f, nextH - prevH);
            float t = Mathf.Clamp01((curGlobalH - prevH) / span);
            ApplyInterpolated(prevKey, nextKey, t);
        }

        private void ApplyInterpolated(DramaKey from, DramaKey to, float t)
        {
            _sunAzimuth = Mathf.LerpAngle(from.sunAzimuth, to.sunAzimuth, t);
            _clouds = Mathf.Lerp(from.clouds, to.clouds, t);
            _rain = Mathf.Lerp(from.rain, to.rain, t);
            _wetness = Mathf.Lerp(from.wetness, to.wetness, t);
            _windAngle = Mathf.LerpAngle(from.windAngle, to.windAngle, t);
            _windSpeed = Mathf.Lerp(from.windSpeed, to.windSpeed, t);

            ApplyCloudMaterial(
                Mathf.Lerp(from.cloudScale, to.cloudScale, t),
                Mathf.Lerp(from.cloudSoftness, to.cloudSoftness, t),
                Mathf.Lerp(from.cloudLightStrength, to.cloudLightStrength, t)
            );
            ApplyGlobals();
        }

        private static string FormatHour(float h)
        {
            h = Mathf.Repeat(h, 24f);
            int hh = Mathf.FloorToInt(h);
            int mm = Mathf.FloorToInt((h - hh) * 60f);
            return $"{hh:00}:{mm:00}";
        }

        private void SaveDramaTable()
        {
            EnsureDramaInitialized();
            string dir = Path.GetDirectoryName(DramaJsonPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(DramaJsonPath, JsonUtility.ToJson(_drama, true));
            AssetDatabase.Refresh();
        }

        private void LoadDramaTable()
        {
            if (File.Exists(DramaJsonPath))
            {
                try
                {
                    string json = File.ReadAllText(DramaJsonPath);
                    var loaded = JsonUtility.FromJson<DramaTableData>(json);
                    if (loaded != null && loaded.days != null && loaded.days.Count > 0)
                        _drama = loaded;
                }
                catch { }
            }
            EnsureDramaInitialized();
        }
    }
}
#endif