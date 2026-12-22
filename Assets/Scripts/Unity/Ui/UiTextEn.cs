using System.Collections.Generic;

namespace DBV.Unity
{
    /// <summary>UiText 영문 표. 한글 표(UiTextKo)와 키 집합과 {n} 개수가 같아야 한다(시험이 지킨다).</summary>
    internal static class UiTextEn
    {
        /// <summary>마을·공유·탐험 문구(에디터 문구는 UiTextEnEditor). Table에서 둘이 합쳐진다.</summary>
        private static readonly Dictionary<string, string> Base = new Dictionary<string, string>
        {
            // 공통
            { "common.cancel", "Cancel" },
            { "common.delete", "Delete" },
            { "lang.switch", "한국어" },

            // 마을
            { "village.build", "Build Dungeon" },
            { "village.imported", "Imported Dungeons" },
            { "village.mine", "My Dungeons" },
            { "village.mine.dormant", "My Dungeons ({0} dormant)" },
            { "village.dormant", "Dormant dungeons: {0}" },
            { "mydungeons.title", "My Dungeons (top is paid first)" },
            { "mydungeons.empty", "No saved dungeons yet.\nBuild one and clear it yourself." },
            { "mydungeons.active", "Running" },
            { "mydungeons.dormant", "Dormant {0}h" },
            { "mydungeons.rates", "Upkeep Wood {0}, Stone {1} /h    Income Gold +{2} /h" },
            { "mydungeons.unreadable", "Could not read the dungeon file" },
            { "mydungeons.up", "▲" },
            { "mydungeons.down", "▼" },
            { "mydungeons.resume", "Resume" },
            { "mydungeons.resumed", "The dungeon is running again" },
            { "mydungeons.resume_failed", "Not enough resources to resume" },
            { "mydungeons.cannot_explore", "A dormant dungeon cannot be explored" },
            { "village.building.lumber_yard", "Lumber Yard" },
            { "village.building.quarry", "Quarry" },
            { "village.delete.message", "Delete this imported dungeon?\n{0}\nThis cannot be undone." },

            // 마을 경제 (docs/specs/_archive/village-economy.md §4.5)
            { "village.resources", "Wood {0}    Stone {1}    Gold {2}" },
            { "village.pending", "Ready: Wood +{0}  Stone +{1}" },
            { "village.collect", "Collect" },
            { "village.collected", "Collected: Wood +{0}, Stone +{1}" },
            { "village.pending.icon", "+{0}" },
            { "village.level", "Lv {0}" },
            { "village.unbuilt", "Not built" },
            { "village.rate.wood", "Wood +{0}/h" },
            { "village.rate.stone", "Stone +{0}/h" },
            { "village.cost", "Next: Wood {0}" },
            { "village.cost.max", "Max level" },
            { "village.row", "{0}  {1}\n{2}   {3}" },
            { "village.action.build", "Build" },
            { "village.action.upgrade", "Upgrade" },
            { "village.action.max", "Max" },
            { "village.built", "{0} built" },
            { "village.upgraded", "{0} reached Lv {1}" },
            { "village.build.started", "Construction started: {0} ({1})" },
            { "village.build.remaining", "Building {0}" },
            { "village.build.ready", "Done: click to apply" },
            { "village.build.done_notice", "{0} is ready. Click the building to apply." },
            { "village.action.building", "Building" },
            { "village.action.complete", "Complete" },
            { "village.save.failed", "Could not save the village" },
            { "village.save.recovered", "The save file was damaged. Starting a new village (old file kept as {0})." },
            { "village.save.disabled", "Could not read the save file. Progress will not be saved this time." },
            { "village.debug.skip", "+{0}h" },
            { "village.debug.skipped", "[Dev] Skipped {0}h (total +{1}h)" },

            // 가져온 던전 팝업
            { "popup.tab.imported", "Imported" },
            { "popup.tab.inbox", "Inbox" },
            { "popup.paste", "Paste Code" },
            { "popup.empty.imported", "Nothing imported yet.\nPaste a code or use the Inbox tab." },
            { "popup.empty.inbox", "Put .json files in:\n{0}" },
            { "popup.room.one", "{0} room" },
            { "popup.room.many", "{0} rooms" },
            { "popup.explore", "Explore" },
            { "popup.import", "Import" },

            // 공유 오류
            { "share.error.too_large", "Too large to import" },
            { "share.error.unknown_format", "Not a dungeon share code or file" },
            { "share.error.bad_encoding", "Share code is damaged or incomplete" },
            { "share.error.bad_envelope", "Share data is malformed" },
            { "share.error.invalid_dungeon", "Dungeon data is invalid" },
            { "share.error.not_solvable", "This dungeon cannot be cleared" },
            { "share.error.not_cleared", "The clear record does not clear this dungeon" },
            { "share.error.no_saved", "No saved dungeon to share. Save it first." },
            { "share.error.storage_failed", "Could not write the file" },
            { "share.error.failed", "Share failed" },

            // 공유 진행 문구
            { "share.busy", "Another share task is running" },
            { "share.importing", "Importing..." },
            { "share.list_full", "Imported list is full (50). Delete one first." },
            { "share.damaged", "Imported dungeon is damaged" },
            { "share.clipboard_empty", "Clipboard is empty" },
            { "share.deleted", "Deleted" },
            { "share.already", " (already in list)" },
            { "share.imported", "Imported: {0} (#{1})" },
            { "share.exporting", "Exporting..." },
            { "share.unsaved", " (unsaved edits are not included)" },
            { "share.exported", "Exported: {0}" },
            { "share.code_copied", "Code copied ({0} chars)" },

            // 탐험
            { "explore.cleared", "Cleared! ({0} moves)" },
            { "explore.result_hint", "Press Esc or the button to return to the village." },
            { "explore.return", "Return to Village (Esc)" },
            { "explore.exit", "Exit Explore (Esc)" },

            // 플레이 HUD
            { "play.hud.keys", "Keys {0}" },
            { "play.hud.boss_key", "  BossKey" },
            { "play.hud.bomb", "  Bomb" },
            { "play.hud.moves", "  Moves {0}" },
            { "play.hud.cleared", "CLEARED!  (R: restart)" },
            { "play.hud.controls", "WASD / Arrows: move   Space / J: attack   F: interact   R: restart" },
            { "play.hud.hp", "HP {0}/{1}" },
            { "play.hud.dead", "You fell! Starting over from the entrance..." },
            { "play.prompt.reset", "F: Reset blocks" },
            { "play.fx.open", "FX" },
            { "play.fx.on", "ON" },
            { "play.fx.off", "OFF" },
            { "play.fx.row.hit_normal", "You hit a monster" },
            { "play.fx.row.hit_boss", "You hit the boss" },
            { "play.fx.row.hurt_normal", "A monster hits you" },
            { "play.fx.row.hurt_slash", "Boss slash hits you" },
            { "play.fx.row.hurt_slam", "Boss slam hits you" },
            { "play.fx.col.hitstop", "Hit stop" },
            { "play.fx.col.flash", "Flash" },
            { "play.fx.col.knockback", "Knockback" },
            { "play.fx.col.shake", "Shake" },
            { "play.fx.col.shockwave", "Shockwave" },
            { "play.fx.col.blink", "Blink" },
            { "play.fx.reset", "Defaults" },
            { "play.fx.all_on", "All on" },
            { "play.fx.all_off", "All off" },
            { "play.fx.stop_scale", "Stop x{0}" },
            { "play.fx.ground", "Ground (temp)" },
            { "play.fx.ground.floor", "Floor" },
            { "play.fx.ground.ice", "Ice" },
            { "play.fx.marker", "Floor warning" },
            { "play.fx.marker.normal", "Monster slash {0}" },
            { "play.fx.marker.boss_slash", "Boss slash {0}" },
            { "play.fx.marker.boss_slam", "Boss slam {0}" },
        };

        internal static readonly Dictionary<string, string> Table = UiText.Merge(Base, UiTextEnEditor.Entries);
    }
}
