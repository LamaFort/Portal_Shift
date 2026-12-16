using System;
using UnityEngine;

namespace PortalShift
{
    public static class SaveTests
    {
        static void Expect(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("Save test failed: " + message);
        }

        public static void Run()
        {
            string key = "PortalShift.SaveTest." + Guid.NewGuid().ToString("N");
            string board = key + ".v1.Board";
            CampaignSave Load() => new CampaignSave(key);
            bool HasBoard() => Load().TryResume(out _, out _, out _, out _);
            try
            {
                var save = Load();
                Expect(!save.Started && !save.Finished && save.Cleared == 0 && !HasBoard(), "fresh start");
                Expect(save.Hints && save.Volume == 1 && save.Scale == 0, "defaults");
                Expect(save.PositionCm == new Vector3Int(0,-50,47), "default eye-relative placement");
                save.SetPosition(new(500,-500,-500));
                Expect(save.PositionCm == new Vector3Int(20,-70,37), "placement bounds");
                save.SetPosition(new(-500,500,500));
                Expect(save.PositionCm == new Vector3Int(-20,-30,67), "opposite placement bounds");
                save.SetPosition(new(10,-45,52));
                save.SaveSettings();
                Expect(Load().PositionCm == new Vector3Int(10,-45,52), "reload placement");
                PlayerPrefs.SetInt(key + ".RightCm",int.MaxValue);
                PlayerPrefs.SetInt(key + ".ForwardCm",43);
                Expect(Load().PositionCm == new Vector3Int(0,-45,47), "repair invalid axes independently");
                save.SaveSettings();
                save.Checkpoint(0, 0, 0, 1, 0);
                Expect(Load().Started && HasBoard(), "started first chamber without a cube");
                save.Checkpoint(0, 2, 0, 0, 0);
                save.Checkpoint(0, 0, -1, 0, 0);
                save.Checkpoint(0, 0, 0, -1, 0);
                save.Checkpoint(0, 0, 0, 0, 1);
                Expect(Load().TryResume(out _, out _, out int firstSlot, out _) && firstSlot == 1,
                    "invalid positions must not replace the previous checkpoint");
                save.Complete(0);
                Expect(Load().Cleared == 1 && !HasBoard(), "clear checkpoint on completion");
                save.ResetProgress();

                PlayerPrefs.SetInt(key, 15);
                PlayerPrefs.SetInt(key + ".Layout", 123);
                save = Load();
                Expect(save.Cleared == 15 && !save.Finished && !HasBoard() &&
                    !PlayerPrefs.HasKey(key) && !PlayerPrefs.HasKey(key + ".Layout"), "legacy migration");
                save.Checkpoint(15, 1, 145, 1, 2);
                save.Checkpoint(14, 0, 100, 1, 0);
                save.Complete(14);
                save.Complete(16);
                Expect(Load().TryResume(out int stage, out int rotation, out int slot, out int cube) &&
                    stage == 1 && rotation == 145 && slot == 1 && cube == 2 && Load().Cleared == 15,
                    "replay and future chambers must leave the current stage intact");
                save.Checkpoint(15, 2, 111, 2, 1);
                Expect(Load().TryResume(out stage, out _, out _, out _) && stage == 2, "second stop");

                var original = Campaign.Levels[15];
                try
                {
                    Campaign.Levels[15] = Campaign.Levels[16];
                    Expect(!HasBoard() && Load().Cleared == 15, "incompatible layout");
                }
                finally { Campaign.Levels[15] = original; }
                PlayerPrefs.SetString(board, PlayerPrefs.GetString(board).Replace("|111|", "|112|"));
                Expect(!HasBoard(), "changed mirror bits with old checksum");
                PlayerPrefs.SetString(board, "1|6|");
                Expect(!HasBoard() && Load().Cleared == 15, "incomplete checkpoint");

                save.Volume = .4f;
                save.Hints = false;
                save.Scale = .65f;
                save.SaveSettings();
                save.ResetProgress();
                PlayerPrefs.SetInt(key, 19);
                Expect(!Load().Finished, "last chamber is not yet a win");
                save = Load();
                save.Complete(19);
                save.Complete(19);
                Expect(Load().Finished && Load().Cleared == 20 && !HasBoard(), "final closure");
                save.ResetProgress();
                PlayerPrefs.SetInt(key, 19);
                PlayerPrefs.SetInt(key + ".Complete", 1);
                PlayerPrefs.SetInt(key + ".Layout", 123);
                save = Load();
                Expect(save.Finished && save.Cleared == 20, "legacy final");
                save.ResetProgress();
                save = Load();
                Expect(!save.Started && !HasBoard() && !PlayerPrefs.HasKey(key + ".Complete") &&
                    !save.Hints && save.Scale == .65f && save.Volume == .4f, "reset preserves settings only");
                Expect(save.PositionCm == new Vector3Int(10,-45,52), "progress reset preserves board placement");
                Debug.Log("Portal Shift POSITION SAVE PASS: defaults, bounds, reload, invalid axes and progress reset.");
                PlayerPrefs.SetInt(key + ".v1.Cleared", -30);
                PlayerPrefs.SetInt(key, 500);
                Expect(!Load().Started && !HasBoard(), "out-of-range progress");
                Debug.Log("Portal Shift SAVE PASS: migration, stages, replay, invalid data, finale and reset.");
            }
            finally
            {
                foreach (string suffix in new[] { "", ".Complete", ".Layout", ".v1.Cleared",
                    ".v1.Board", ".Volume", ".Hints", ".Scale", ".RightCm", ".UpCm", ".ForwardCm" })
                    PlayerPrefs.DeleteKey(key + suffix);
                PlayerPrefs.Save();
            }
        }
    }
}
