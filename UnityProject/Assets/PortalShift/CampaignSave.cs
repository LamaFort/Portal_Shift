using UnityEngine;

namespace PortalShift
{
    // Cleared is also the zero-based index of the next unfinished chamber.
    // A bad or obsolete board must never cost the player previously cleared chambers.
    public sealed class CampaignSave
    {
        readonly string key, progressKey, boardKey;
        public int Cleared { get; private set; }
        public bool Started { get; private set; }
        public bool Finished => Cleared == Campaign.Levels.Length;
        public float Volume { get; set; }
        public bool Hints { get; set; }
        public float Scale { get; set; }
        // Front row centre in centimetres from the eyes, along right, up and
        // horizontal forward. Never store a room pose or multiply by model scale.
        public const int PositionStep = 5;
        public static readonly Vector3Int DefaultPosition = new(0,-50,47);
        public static readonly Vector3Int MinPosition = new(-20,-70,37);
        public static readonly Vector3Int MaxPosition = new(20,-30,67);
        public Vector3Int PositionCm { get; private set; }

        public void SetPosition(Vector3Int cm)
        {
            cm.Clamp(MinPosition,MaxPosition);
            PositionCm = cm;
        }

        public CampaignSave(string key)
        {
            this.key = key;
            progressKey = key + ".v1.Cleared";
            boardKey = key + ".v1.Board";
            Volume = SafeVolume(PlayerPrefs.GetFloat(key + ".Volume", 1f));
            Hints = PlayerPrefs.GetInt(key + ".Hints", 1) != 0;
            Scale = SafeScale(PlayerPrefs.GetFloat(key + ".Scale"));
            int ReadAxis(string suffix, int axis)
            {
                int fallback = DefaultPosition[axis];
                int cm = PlayerPrefs.GetInt(key + suffix, fallback);
                return cm >= MinPosition[axis] && cm <= MaxPosition[axis] &&
                    (cm-fallback) % PositionStep == 0 ? cm : fallback;
            }
            PositionCm = new(ReadAxis(".RightCm",0),ReadAxis(".UpCm",1),ReadAxis(".ForwardCm",2));

            int saved = PlayerPrefs.GetInt(progressKey, -1);
            if (saved >= 0 && saved <= Campaign.Levels.Length)
            {
                Started = true;
                Cleared = saved;
                return;
            }

            // Version 05 kept the final chamber's index and a separate completion flag.
            int legacy = PlayerPrefs.GetInt(key, -1);
            if (legacy < 0 || legacy >= Campaign.Levels.Length) return;
            Started = true;
            Cleared = legacy;
            if (legacy == Campaign.Levels.Length - 1 && PlayerPrefs.GetInt(key + ".Complete") == 1)
                Cleared++;
            PlayerPrefs.SetInt(progressKey, Cleared);
            PlayerPrefs.DeleteKey(boardKey);
            DeleteLegacy();
            PlayerPrefs.Save();
        }

        public void Complete(int index)
        {
            if (Finished || index != Cleared) return;
            Started = true;
            Cleared++;
            PlayerPrefs.SetInt(progressKey, Cleared);
            PlayerPrefs.DeleteKey(boardKey);
            PlayerPrefs.Save();
        }

        public void ResetProgress()
        {
            Started = false;
            Cleared = 0;
            PlayerPrefs.DeleteKey(progressKey);
            PlayerPrefs.DeleteKey(boardKey);
            DeleteLegacy();
            PlayerPrefs.Save();
        }

        void DeleteLegacy()
        {
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.DeleteKey(key + ".Complete");
            PlayerPrefs.DeleteKey(key + ".Layout");
        }

        static float SafeVolume(float value) => float.IsNaN(value) ? 1f : Mathf.Clamp01(value);
        static float SafeScale(float value) => value == .65f || value == 1f ? value : 0f;

        public void SaveSettings()
        {
            Volume = SafeVolume(Volume);
            Scale = SafeScale(Scale);
            PlayerPrefs.SetFloat(key + ".Volume", Volume);
            PlayerPrefs.SetInt(key + ".Hints", Hints ? 1 : 0);
            PlayerPrefs.SetFloat(key + ".Scale", Scale);
            PlayerPrefs.SetInt(key + ".RightCm",PositionCm.x);
            PlayerPrefs.SetInt(key + ".UpCm",PositionCm.y);
            PlayerPrefs.SetInt(key + ".ForwardCm",PositionCm.z);
            PlayerPrefs.Save();
        }

        // The controller calls this only at rest, before a transfer or after landing.
        public void Checkpoint(int index, int stage, int rotation, int slot, int cubeSlot)
        {
            if (index != Cleared || !Valid(stage, rotation, slot, cubeSlot)) return;
            string value = Encode(stage, rotation, slot, cubeSlot);
            if (Started && PlayerPrefs.GetString(boardKey) == value) return;
            Started = true;
            PlayerPrefs.SetInt(progressKey, Cleared);
            PlayerPrefs.SetString(boardKey, value);
            PlayerPrefs.Save();
        }

        public bool TryResume(out int stage, out int rotation, out int slot, out int cubeSlot)
        {
            stage = rotation = slot = cubeSlot = 0;
            if (!Started || Finished || !PlayerPrefs.HasKey(boardKey)) return false;
            string value = PlayerPrefs.GetString(boardKey);
            string[] fields = value.Split('|');
            if (fields.Length != 5 || !int.TryParse(fields[0], out int step) ||
                !int.TryParse(fields[1], out int mirrors) || !int.TryParse(fields[2], out int portal) ||
                !int.TryParse(fields[3], out int cube) || !Valid(step, mirrors, portal, cube) ||
                Encode(step, mirrors, portal, cube) != value) return false;
            stage = step;
            rotation = mirrors;
            slot = portal;
            cubeSlot = cube;
            return true;
        }

        bool Valid(int stage, int rotation, int slot, int cube)
        {
            if (Finished) return false;
            var level = Campaign.Levels[Cleared];
            // Spare mirrors also turn. Level.Mask covers only the solution mirrors.
            return stage >= 0 && stage <= (level.Staged ? 2 : 0) &&
                rotation >= 0 && rotation < (1 << level.Mirrors.Length) &&
                slot >= 0 && slot < level.Sockets.Length && cube >= 0 && cube <= level.ClearDock;
        }

        string Encode(int stage, int mirrors, int slot, int cube)
        {
            // Stable across sessions and platforms. Include the order of every indexed
            // device so a reordered layout rejects even in-range positions.
            uint hash = 2166136261;
            void Mix(int value) => hash = unchecked((hash ^ (uint)value) * 16777619u);
            void Point(Vector2Int p) { Mix(p.x); Mix(p.y); }
            void Points(Vector2Int[] cells) { Mix(cells.Length); foreach (var cell in cells) Point(cell); }

            var level = Campaign.Levels[Cleared];
            Mix(Cleared);
            Mix(level.Sources);
            Mix(level.Pairs);
            Mix(level.InitialMirrors);
            Point(level.PortalExit);
            Points(level.Mirrors);
            Points(level.Sockets);
            Points(level.CubeSlots);
            foreach (var circuit in level.Circuits)
            {
                Mix((int)circuit.Target);
                Point(circuit.Source);
                Point(circuit.Direction);
                Point(circuit.Sensor);
                Point(circuit.Incoming);
            }
            Mix(stage);
            Mix(mirrors);
            Mix(slot);
            Mix(cube);
            return $"{stage}|{mirrors}|{slot}|{cube}|{hash:X8}";
        }
    }
}
