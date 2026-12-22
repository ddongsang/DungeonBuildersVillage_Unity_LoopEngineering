using System.Collections.Generic;

namespace DBV.Unity
{
    /// <summary>UiText 한글 표. 영문 표(UiTextEn)와 키 집합과 {n} 개수가 같아야 한다(시험이 지킨다).</summary>
    internal static class UiTextKo
    {
        /// <summary>마을·공유·탐험 문구(에디터 문구는 UiTextKoEditor). Table에서 둘이 합쳐진다.</summary>
        private static readonly Dictionary<string, string> Base = new Dictionary<string, string>
        {
            // 공통
            { "common.cancel", "취소" },
            { "common.delete", "삭제" },
            { "lang.switch", "English" },

            // 마을
            { "village.build", "던전 만들기" },
            { "village.mine", "내 던전" },
            { "village.mine.dormant", "내 던전 (휴면 {0})" },
            { "village.dormant", "휴면 던전 {0}개" },
            { "mydungeons.title", "내 던전 (위쪽부터 유지비를 냅니다)" },
            { "mydungeons.empty", "저장한 던전이 없습니다.\n던전을 만들고 직접 클리어하세요." },
            { "mydungeons.active", "운영 중" },
            { "mydungeons.dormant", "휴면 {0}시간" },
            { "mydungeons.rates", "유지비 Wood {0}, Stone {1} /h    수입 Gold +{2} /h" },
            { "mydungeons.unreadable", "던전 파일을 읽지 못했습니다" },
            { "mydungeons.up", "▲" },
            { "mydungeons.down", "▼" },
            { "mydungeons.resume", "재개" },
            { "mydungeons.resumed", "던전 운영을 다시 시작했습니다" },
            { "mydungeons.resume_failed", "자원이 부족해 재개할 수 없습니다" },
            { "mydungeons.cannot_explore", "휴면 중인 던전은 탐험할 수 없습니다" },
            { "village.imported", "가져온 던전" },
            { "village.building.lumber_yard", "벌목장" },
            { "village.building.quarry", "채석장" },
            { "village.delete.message", "이 가져온 던전을 삭제할까요?\n{0}\n되돌릴 수 없습니다." },

            // 마을 경제 (docs/specs/_archive/village-economy.md §4.5)
            { "village.resources", "목재 {0}    석재 {1}    골드 {2}" },
            { "village.pending", "쌓인 생산: 목재 +{0}  석재 +{1}" },
            { "village.collect", "수령" },
            { "village.collected", "수령: 목재 +{0}, 석재 +{1}" },
            { "village.pending.icon", "+{0}" },
            { "village.level", "Lv {0}" },
            { "village.unbuilt", "미건설" },
            { "village.rate.wood", "목재 +{0}/시간" },
            { "village.rate.stone", "석재 +{0}/시간" },
            { "village.cost", "다음: 목재 {0}" },
            { "village.cost.max", "최대 레벨" },
            { "village.row", "{0}  {1}\n{2}   {3}" },
            { "village.action.build", "건설" },
            { "village.action.upgrade", "업그레이드" },
            { "village.action.max", "최대" },
            { "village.built", "{0} 건설 완료" },
            { "village.upgraded", "{0} Lv {1}로 올렸습니다" },
            { "village.build.started", "건설 시작: {0} ({1})" },
            { "village.build.remaining", "건설 중 {0}" },
            { "village.build.ready", "완료됨 · 눌러서 적용" },
            { "village.build.done_notice", "{0} 공사가 끝났습니다. 건물을 눌러 적용하세요." },
            { "village.action.building", "건설 중" },
            { "village.action.complete", "완료" },
            { "village.save.failed", "마을을 저장하지 못했습니다" },
            { "village.save.recovered", "저장 파일이 손상되어 새 마을로 시작합니다(옛 파일은 {0}에 보관)." },
            { "village.save.disabled", "저장 파일을 읽지 못해 이번에는 진행 상황을 저장하지 않습니다." },
            { "village.debug.skip", "+{0}h" },
            { "village.debug.skipped", "[개발] {0}시간 건너뜀 (누적 +{1}h)" },

            // 가져온 던전 팝업
            { "popup.tab.imported", "가져옴" },
            { "popup.tab.inbox", "받은 편지함" },
            { "popup.paste", "코드 붙여넣기" },
            { "popup.empty.imported", "가져온 던전이 없습니다.\n코드를 붙여넣거나 받은 편지함 탭을 쓰세요." },
            { "popup.empty.inbox", "여기에 .json 파일을 넣으세요:\n{0}" },
            { "popup.room.one", "방 {0}개" },
            { "popup.room.many", "방 {0}개" },
            { "popup.explore", "탐험" },
            { "popup.import", "가져오기" },

            // 공유 오류
            { "share.error.too_large", "너무 커서 가져올 수 없습니다" },
            { "share.error.unknown_format", "던전 공유 코드나 파일이 아닙니다" },
            { "share.error.bad_encoding", "공유 코드가 손상되었거나 일부가 빠졌습니다" },
            { "share.error.bad_envelope", "공유 데이터 형식이 잘못되었습니다" },
            { "share.error.invalid_dungeon", "던전 데이터가 올바르지 않습니다" },
            { "share.error.not_solvable", "이 던전은 클리어할 수 없습니다" },
            { "share.error.not_cleared", "클리어 기록으로는 이 던전을 클리어할 수 없습니다" },
            { "share.error.no_saved", "공유할 저장된 던전이 없습니다. 먼저 저장하세요." },
            { "share.error.storage_failed", "파일을 쓸 수 없습니다" },
            { "share.error.failed", "공유에 실패했습니다" },

            // 공유 진행 문구
            { "share.busy", "다른 공유 작업이 실행 중입니다" },
            { "share.importing", "가져오는 중..." },
            { "share.list_full", "가져온 목록이 가득 찼습니다(50개). 하나를 먼저 삭제하세요." },
            { "share.damaged", "가져온 던전이 손상되었습니다" },
            { "share.clipboard_empty", "클립보드가 비어 있습니다" },
            { "share.deleted", "삭제했습니다" },
            { "share.already", " (이미 목록에 있음)" },
            { "share.imported", "가져옴: {0} (#{1})" },
            { "share.exporting", "내보내는 중..." },
            { "share.unsaved", " (저장하지 않은 편집은 포함되지 않음)" },
            { "share.exported", "내보냄: {0}" },
            { "share.code_copied", "코드를 복사했습니다({0}자)" },

            // 탐험
            { "explore.cleared", "클리어! ({0}번 이동)" },
            { "explore.result_hint", "Esc 또는 버튼으로 마을에 돌아가세요." },
            { "explore.return", "마을로 돌아가기 (Esc)" },
            { "explore.exit", "탐험 종료 (Esc)" },

            // 플레이 HUD
            { "play.hud.keys", "열쇠 {0}" },
            { "play.hud.boss_key", "  보스 열쇠" },
            { "play.hud.bomb", "  폭탄" },
            { "play.hud.moves", "  이동 {0}" },
            { "play.hud.cleared", "클리어!  (R: 다시 시작)" },
            { "play.hud.controls", "WASD / 방향키: 이동   Space / J: 공격   F: 상호작용   R: 다시 시작" },
            { "play.hud.hp", "체력 {0}/{1}" },
            { "play.hud.dead", "쓰러졌다! 입구부터 다시 시작합니다..." },
            { "play.prompt.reset", "F: 블록 되돌리기" },
            { "play.fx.open", "FX" },
            { "play.fx.on", "켬" },
            { "play.fx.off", "끔" },
            { "play.fx.row.hit_normal", "일반 적을 때림" },
            { "play.fx.row.hit_boss", "보스를 때림" },
            { "play.fx.row.hurt_normal", "일반 적에게 맞음" },
            { "play.fx.row.hurt_slash", "보스 평타에 맞음" },
            { "play.fx.row.hurt_slam", "보스 내려찍기에 맞음" },
            { "play.fx.col.hitstop", "히트 스톱" },
            { "play.fx.col.flash", "흰 반짝" },
            { "play.fx.col.knockback", "넉백" },
            { "play.fx.col.shake", "흔들림" },
            { "play.fx.col.shockwave", "쇼크웨이브" },
            { "play.fx.col.blink", "무적 깜빡임" },
            { "play.fx.reset", "기본값" },
            { "play.fx.all_on", "모두 켬" },
            { "play.fx.all_off", "모두 끔" },
            { "play.fx.stop_scale", "정지 x{0}" },
            { "play.fx.ground", "지면 (임시)" },
            { "play.fx.ground.floor", "바닥" },
            { "play.fx.ground.ice", "얼음" },
            { "play.fx.marker", "예고 바닥 표시" },
            { "play.fx.marker.normal", "일반 평타 {0}" },
            { "play.fx.marker.boss_slash", "보스 평타 {0}" },
            { "play.fx.marker.boss_slam", "보스 내려찍기 {0}" },
        };

        internal static readonly Dictionary<string, string> Table = UiText.Merge(Base, UiTextKoEditor.Entries);
    }
}
