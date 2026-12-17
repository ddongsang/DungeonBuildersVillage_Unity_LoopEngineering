using System;
using System.Collections.Generic;
using System.Text;
using DBV.Core.Dungeon.Play;
using DBV.Core.Dungeon.Solver;

namespace DBV.Core.Dungeon.Edit
{
    /// <summary>
    /// 제작자가 직접 깬 이동 기록 (docs/specs/_archive/m5-editor.md §4.3). 던전 해시를 두지 않는다: 저장 때마다 현재 던전에 재생해
    /// 판정하므로 던전을 고쳐 길이 막히면 자동으로 무효가 된다. Moves는 U(위) R(오른쪽) D(아래) L(왼쪽) F(상호작용, M4.1: block_reset 발동).
    /// </summary>
    public sealed class ClearProof
    {
        public const int CurrentSchemaVersion = 1;

        /// <summary>[임시] 이동 수 상한.</summary>
        public const int MaxMoves = 20000;

        /// <summary>[임시] 증명 JSON 크기 상한(UTF-8 바이트).</summary>
        public const int MaxJsonBytes = 65536;

        public int SchemaVersion = CurrentSchemaVersion;
        public string Moves;

        public static ClearProof FromMoves(IList<PlayAction> moves)
        {
            if (moves == null)
            {
                throw new ArgumentNullException("moves");
            }

            var sb = new StringBuilder(moves.Count);
            foreach (PlayAction m in moves)
            {
                sb.Append(CharOf(m));
            }

            return new ClearProof { Moves = sb.ToString() };
        }

        /// <summary>세션이 클리어 상태일 때만 History로 증명을 만든다. 아니거나 이동이 상한을 넘으면 null.</summary>
        public static ClearProof FromSession(DungeonSession session)
        {
            if (session == null || !session.IsCleared || session.History.Count < 1 || session.History.Count > MaxMoves)
            {
                return null;
            }

            return FromMoves(new List<PlayAction>(session.History));
        }

        /// <summary>
        /// 퍼즐 상태가 이전과 같아지는 구간을 잘라낸 행동 목록 (docs/specs/_archive/combat-and-look.md §4.1). 왔다 갔다 한 이동이 사라지고
        /// 마지막 상태는 원래 목록과 같다. 재생 중 거부되는 행동이 있으면(검증하지 않은 입력) 원래 목록을 그대로 돌려준다.
        /// </summary>
        public static List<PlayAction> Compact(DungeonData dungeon, IList<PlayAction> moves)
        {
            if (dungeon == null)
            {
                throw new ArgumentNullException("dungeon");
            }

            if (moves == null)
            {
                throw new ArgumentNullException("moves");
            }

            var model = new PuzzleModel(dungeon);
            int[] state = model.Initial();
            var keys = new List<string> { PuzzleModel.StateKey(state) };
            var index = new Dictionary<string, int> { { keys[0], 0 } };
            var kept = new List<PlayAction>(moves.Count);
            foreach (PlayAction a in moves)
            {
                state = model.Apply(state, a);
                if (state == null)
                {
                    return new List<PlayAction>(moves);
                }

                string key = PuzzleModel.StateKey(state);
                int seen;
                if (index.TryGetValue(key, out seen))
                {
                    for (int i = keys.Count - 1; i > seen; i--)
                    {
                        index.Remove(keys[i]);
                        keys.RemoveAt(i);
                    }

                    kept.RemoveRange(seen, kept.Count - seen);
                    continue;
                }

                kept.Add(a);
                keys.Add(key);
                index[key] = keys.Count - 1;
            }

            return kept;
        }

        /// <summary>Moves를 행동 목록으로. 비었거나 길이 상한 초과, URDLF 밖 문자가 있으면 false.</summary>
        public bool TryDecode(out List<PlayAction> moves)
        {
            moves = null;
            if (Moves == null || Moves.Length < 1 || Moves.Length > MaxMoves)
            {
                return false;
            }

            var list = new List<PlayAction>(Moves.Length);
            foreach (char c in Moves)
            {
                PlayAction d;
                if (!TryAction(c, out d))
                {
                    return false;
                }

                list.Add(d);
            }

            moves = list;
            return true;
        }

        public static char CharOf(PlayAction d)
        {
            switch (d)
            {
                case PlayAction.Up: return 'U';
                case PlayAction.Right: return 'R';
                case PlayAction.Down: return 'D';
                case PlayAction.Left: return 'L';
                case PlayAction.Interact: return 'F';
                default: throw new ArgumentOutOfRangeException("d", d, "undefined action");
            }
        }

        public static bool TryAction(char c, out PlayAction d)
        {
            switch (c)
            {
                case 'U': d = PlayAction.Up; return true;
                case 'R': d = PlayAction.Right; return true;
                case 'D': d = PlayAction.Down; return true;
                case 'L': d = PlayAction.Left; return true;
                case 'F': d = PlayAction.Interact; return true;
                default: d = PlayAction.Up; return false;
            }
        }
    }
    public enum ProofReadError
    {
        None = 0,
        TooLarge,
        InvalidJson,
        NotAnObject,
        UnknownField,
        DuplicateField,
        MissingField,
        WrongFieldType,
        UnsupportedVersion,
        InvalidMoves
    }

    /// <summary>
    /// 증명 JSON 읽기/쓰기. 입력은 신뢰하지 않는다(M6에서 외부 파일이 들어온다): 표준 JSON만, 필드는 schemaVersion/moves만,
    /// 중복 키, 주석, 후행 쉼표, 최상위 뒤 추가 텍스트를 거부하고 어떤 입력에도 예외를 던지지 않는다.
    /// 모양이 고정이라 Newtonsoft 없이 직접 읽는다(moves는 URDLF뿐이라 이스케이프가 필요 없고 쓰지 못하게 한다).
    /// </summary>
    public static class ClearProofJson
    {
        public static string Write(ClearProof proof)
        {
            if (proof == null)
            {
                throw new ArgumentNullException("proof");
            }

            return "{\n  \"schemaVersion\": " + proof.SchemaVersion.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                   ",\n  \"moves\": \"" + proof.Moves + "\"\n}";
        }

        public static bool TryRead(string json, out ClearProof proof, out ProofReadError error)
        {
            proof = null;
            error = ProofReadError.None;
            if (json == null)
            {
                error = ProofReadError.InvalidJson;
                return false;
            }

            if (Encoding.UTF8.GetByteCount(json) > ClearProof.MaxJsonBytes)
            {
                error = ProofReadError.TooLarge;
                return false;
            }

            int i = 0;
            SkipWhitespace(json, ref i);
            if (i >= json.Length)
            {
                error = ProofReadError.InvalidJson;
                return false;
            }

            if (json[i] != '{')
            {
                error = "[\"tfn-0123456789".IndexOf(json[i]) >= 0 ? ProofReadError.NotAnObject : ProofReadError.InvalidJson;
                return false;
            }

            i++;
            bool haveVersion = false;
            bool haveMoves = false;
            string moves = null;
            SkipWhitespace(json, ref i);
            if (i < json.Length && json[i] == '}')
            {
                i++;
            }
            else
            {
                while (true)
                {
                    SkipWhitespace(json, ref i);
                    string key;
                    if (!ReadPlainString(json, ref i, out key))
                    {
                        error = ProofReadError.InvalidJson;
                        return false;
                    }

                    SkipWhitespace(json, ref i);
                    if (i >= json.Length || json[i] != ':')
                    {
                        error = ProofReadError.InvalidJson;
                        return false;
                    }

                    i++;
                    SkipWhitespace(json, ref i);

                    if (key == "schemaVersion")
                    {
                        if (haveVersion)
                        {
                            error = ProofReadError.DuplicateField;
                            return false;
                        }

                        haveVersion = true;
                        string token = ReadToken(json, ref i);
                        if (!CheckVersionToken(token, out error))
                        {
                            return false;
                        }
                    }
                    else if (key == "moves")
                    {
                        if (haveMoves)
                        {
                            error = ProofReadError.DuplicateField;
                            return false;
                        }

                        haveMoves = true;
                        if (i < json.Length && json[i] == '"')
                        {
                            if (!ReadPlainString(json, ref i, out moves))
                            {
                                error = ProofReadError.InvalidMoves;
                                return false;
                            }
                        }
                        else
                        {
                            string token = ReadToken(json, ref i);
                            error = token.Length == 0 ? ProofReadError.InvalidJson : ProofReadError.WrongFieldType;
                            return false;
                        }
                    }
                    else
                    {
                        error = ProofReadError.UnknownField;
                        return false;
                    }

                    SkipWhitespace(json, ref i);
                    if (i >= json.Length)
                    {
                        error = ProofReadError.InvalidJson;
                        return false;
                    }

                    if (json[i] == ',')
                    {
                        i++;
                        continue;
                    }

                    if (json[i] == '}')
                    {
                        i++;
                        break;
                    }

                    error = ProofReadError.InvalidJson;
                    return false;
                }
            }

            SkipWhitespace(json, ref i);
            if (i != json.Length)
            {
                error = ProofReadError.InvalidJson;
                return false;
            }

            if (!haveVersion || !haveMoves)
            {
                error = ProofReadError.MissingField;
                return false;
            }

            var candidate = new ClearProof { SchemaVersion = ClearProof.CurrentSchemaVersion, Moves = moves };
            List<PlayAction> decoded;
            if (!candidate.TryDecode(out decoded))
            {
                error = ProofReadError.InvalidMoves;
                return false;
            }

            proof = candidate;
            return true;
        }

        private static void SkipWhitespace(string s, ref int i)
        {
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n'))
            {
                i++;
            }
        }

        /// <summary>큰따옴표 문자열을 읽는다. 이스케이프와 제어 문자는 지원하지 않는다(false).</summary>
        private static bool ReadPlainString(string s, ref int i, out string value)
        {
            value = null;
            if (i >= s.Length || s[i] != '"')
            {
                return false;
            }

            int start = i + 1;
            int j = start;
            while (j < s.Length && s[j] != '"')
            {
                if (s[j] == '\\' || s[j] < 0x20)
                {
                    return false;
                }

                j++;
            }

            if (j >= s.Length)
            {
                return false;
            }

            value = s.Substring(start, j - start);
            i = j + 1;
            return true;
        }

        private static string ReadToken(string s, ref int i)
        {
            int start = i;
            while (i < s.Length && s[i] != ',' && s[i] != '}' && s[i] != ' ' && s[i] != '\t' && s[i] != '\r' && s[i] != '\n')
            {
                i++;
            }

            return s.Substring(start, i - start);
        }

        private static bool CheckVersionToken(string token, out ProofReadError error)
        {
            error = ProofReadError.None;
            if (token.Length == 0 || token[0] == '"' || token == "null" || token == "true" || token == "false"
                || token[0] == '{' || token[0] == '[')
            {
                error = token.Length == 0 ? ProofReadError.InvalidJson : ProofReadError.WrongFieldType;
                return false;
            }

            bool allDigits = true;
            for (int k = 0; k < token.Length; k++)
            {
                if (token[k] < '0' || token[k] > '9')
                {
                    allDigits = false;
                    break;
                }
            }

            if (allDigits)
            {
                if (token.Length > 1 && token[0] == '0')
                {
                    error = ProofReadError.InvalidJson;
                    return false;
                }

                if (token != "1")
                {
                    error = ProofReadError.UnsupportedVersion;
                    return false;
                }

                return true;
            }

            // 소수/지수/음수처럼 숫자 모양이면 형이 틀린 것, 그 외는 JSON이 아니다.
            bool numberLike = true;
            for (int k = 0; k < token.Length; k++)
            {
                char c = token[k];
                if (!((c >= '0' && c <= '9') || c == '-' || c == '+' || c == '.' || c == 'e' || c == 'E'))
                {
                    numberLike = false;
                    break;
                }
            }

            error = numberLike ? ProofReadError.WrongFieldType : ProofReadError.InvalidJson;
            return false;
        }
    }

    public enum ProofFailure
    {
        None = 0,
        /// <summary>증명이 null이거나 Moves가 비었거나 URDLF 밖 문자/길이 초과.</summary>
        InvalidProof,
        /// <summary>던전으로 세션을 만들 수 없다(구조 오류, 미지원 엔티티).</summary>
        InvalidDungeon,
        /// <summary>Index번째 행동(이동 또는 상호작용)이 막혔다.</summary>
        MoveBlocked,
        /// <summary>끝까지 재생해도 클리어가 아니다.</summary>
        NotCleared,
        /// <summary>마지막 이동 전에 이미 클리어였다(Index = 첫 군더더기 이동).</summary>
        TrailingMoves
    }

    public sealed class ProofResult
    {
        public bool Valid;
        public ProofFailure Reason;
        public int Index;
    }

    /// <summary>증명을 DungeonSession으로 재생해 검증한다. 규칙은 세션(PuzzleModel) 한 곳을 쓴다.</summary>
    public static class ClearProofVerifier
    {
        public static ProofResult Verify(DungeonData dungeon, ClearProof proof)
        {
            List<PlayAction> moves;
            if (proof == null || !proof.TryDecode(out moves))
            {
                return Fail(ProofFailure.InvalidProof, 0);
            }

            SessionCreateResult created = DungeonSession.Create(dungeon);
            if (created.Session == null)
            {
                return Fail(ProofFailure.InvalidDungeon, 0);
            }

            DungeonSession session = created.Session;
            for (int i = 0; i < moves.Count; i++)
            {
                if (!session.TryAct(moves[i]))
                {
                    return Fail(ProofFailure.MoveBlocked, i);
                }

                if (session.IsCleared && i < moves.Count - 1)
                {
                    return Fail(ProofFailure.TrailingMoves, i + 1);
                }
            }

            if (!session.IsCleared)
            {
                return Fail(ProofFailure.NotCleared, moves.Count);
            }

            return new ProofResult { Valid = true, Reason = ProofFailure.None, Index = moves.Count };
        }

        private static ProofResult Fail(ProofFailure reason, int index)
        {
            return new ProofResult { Valid = false, Reason = reason, Index = index };
        }
    }
}
