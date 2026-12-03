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
            { "village.building.lumber_yard", "Lumber Yard" },
            { "village.building.quarry", "Quarry" },
            { "village.delete.message", "Delete this imported dungeon?\n{0}\nThis cannot be undone." },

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
            { "play.hud.controls", "WASD / Arrows: move   F: interact   R: restart" },
            { "play.prompt.reset", "F: Reset blocks" },
        };

        internal static readonly Dictionary<string, string> Table = UiText.Merge(Base, UiTextEnEditor.Entries);
    }
}
