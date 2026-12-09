using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using DBV.Core.Dungeon.Share;
using DBV.Core.Dungeon.Solver;
using DBV.Core.Tests.Dungeon.Edit;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon.Share
{
    /// <summary>docs/specs/_archive/m6-share.md §5, §6: 공유 포맷, 내보내기/가져오기 게이트, 신뢰하지 않는 입력 방어.</summary>
    public class ShareTests
    {
        private static readonly string SolverRoot = ResolveRoot();

        private static string ResolveRoot([CallerFilePath] string thisFile = "")
        {
            return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile), "..", "..", "Samples", "solver"));
        }

        private static IClock Clock()
        {
            return EditUtil.Clock();
        }

        private static string Sample(string name)
        {
            return File.ReadAllText(Path.Combine(SolverRoot, name));
        }

        private static DungeonData Load(string name)
        {
            DungeonLoadResult r = DungeonLoader.Load(Sample(name));
            Assert.IsTrue(r.Success, name + " failed to load");
            return r.Data;
        }

        private static ClearProof ProofFor(DungeonData d)
        {
            SolveResult s = DungeonSolver.Solve(d, new SolverOptions(), Clock());
            Assert.AreEqual(SolveStatus.Solvable, s.Status);
            return ClearProof.FromMoves(s.Path);
        }

        private static string EnvelopeOf(string sampleName)
        {
            DungeonData d = Load(sampleName);
            return ShareEnvelope.Build(d, ProofFor(d));
        }

        private static MemoryDungeonStorage SavedStorage(DungeonData d, ClearProof proof, string key = "k1")
        {
            var s = new MemoryDungeonStorage();
            Assert.IsTrue(s.TryWrite(StorageKind.Saved, key, DungeonWriter.Write(d), ClearProofJson.Write(proof)));
            return s;
        }

        private static string Snapshot(IDungeonStorage s)
        {
            var sb = new StringBuilder();
            foreach (StorageKind kind in new[] { StorageKind.Saved, StorageKind.Draft, StorageKind.Imported })
            {
                foreach (string key in s.List(kind))
                {
                    string d;
                    string p;
                    s.TryRead(kind, key, out d, out p);
                    sb.Append(kind).Append('|').Append(key).Append('|').Append(d).Append('|').Append(p).Append('\n');
                }
            }

            return sb.ToString();
        }

        private static ImportResult Import(string text, IDungeonStorage s)
        {
            return ShareImporter.Import(text, s, Clock());
        }

        private static string GzipBomb(int bytes)
        {
            using (var ms = new MemoryStream())
            {
                using (var gz = new GZipStream(ms, CompressionLevel.Optimal, true))
                {
                    var chunk = new byte[65536];
                    for (int written = 0; written < bytes; written += chunk.Length)
                    {
                        gz.Write(chunk, 0, chunk.Length);
                    }
                }

                return ShareLimits.CodePrefix + Convert.ToBase64String(ms.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            }
        }

        private static string Mutate(string envelope, Action<JObject> edit)
        {
            JObject o = JObject.Parse(envelope);
            edit(o);
            return o.ToString(Newtonsoft.Json.Formatting.None);
        }

        // ---- 왕복 ----

        public static IEnumerable<string> SolvableSamples()
        {
            return new[] { "basic_key.json", "two_keys.json", "switch_door.json", "push_block.json", "bomb_wall.json", "multi_room_boss.json", "one_way_fall.json" };
        }

        [TestCaseSource("SolvableSamples")]
        public void RoundTrip_CodeAndJson_GiveTheSameDungeonAndAValidProof(string sample)
        {
            DungeonData d = Load(sample);
            ClearProof proof = ProofFor(d);
            MemoryDungeonStorage source = SavedStorage(d, proof);

            ExportResult ex = ShareExporter.Export(source, "k1", Clock());
            Assert.IsTrue(ex.Ok, ex.Error.ToString());
            Assert.AreEqual(64, ex.ContentHash.Length);
            Assert.That(ex.Code, Does.StartWith("DBV1:"));
            Assert.LessOrEqual(ex.Code.Length, ShareLimits.MaxShareCodeChars);

            foreach (string text in new[] { ex.Code, ex.EnvelopeJson })
            {
                var target = new MemoryDungeonStorage();
                ImportResult im = Import(text, target);
                Assert.IsTrue(im.Ok, im.Error.ToString());
                Assert.IsTrue(im.Proof.Valid);
                Assert.AreEqual(ex.ContentHash, im.ContentHash);
                Assert.AreEqual("i" + ex.ContentHash.Substring(0, 12), im.Key);
                string json;
                string proofJson;
                Assert.IsTrue(target.TryRead(StorageKind.Imported, im.Key, out json, out proofJson));
                Assert.AreEqual(DungeonWriter.Write(d), json);
                Assert.AreEqual(ClearProofJson.Write(proof), proofJson);
                Assert.AreEqual(0, target.List(StorageKind.Saved).Count, "imported must not mix with saved");
            }
        }

        [Test]
        public void RoundTrip_MaxRoomsDungeon()
        {
            DungeonEditor e = EditUtil.New();
            while (e.Snapshot().Rooms.Count < DungeonLimits.MaxRooms)
            {
                EditUtil.AssertOk(e.AddRoom(DungeonLimits.MaxRoomWidth, DungeonLimits.MaxRoomHeight));
            }

            DungeonData d = e.Snapshot();
            ClearProof proof = ProofFor(d);
            ExportResult ex = ShareExporter.Export(SavedStorage(d, proof), "k1", Clock());
            Assert.IsTrue(ex.Ok, ex.Error.ToString());
            Assert.IsTrue(Import(ex.Code, new MemoryDungeonStorage()).Ok);
        }

        [Test]
        public void Import_SameInputTwice_StoresOneEntryWithTheSameKey()
        {
            string env = EnvelopeOf("basic_key.json");
            var target = new MemoryDungeonStorage();
            ImportResult a = Import(env, target);
            ImportResult b = Import(ShareCodec.Encode(env), target);
            Assert.IsTrue(a.Ok);
            Assert.IsTrue(b.Ok);
            Assert.AreEqual(a.Key, b.Key);
            Assert.AreEqual(1, target.List(StorageKind.Imported).Count);
        }

        // ---- 내용 해시 ----

        [Test]
        public void ContentHash_IgnoresTheProof_ButNotTheDungeon()
        {
            DungeonData d = Load("basic_key.json");
            ClearProof proof = ProofFor(d);

            // 같은 던전에 다른 유효한 증명(앞에 왕복 이동을 붙임)은 같은 키.
            ClearProof other = null;
            foreach (string detour in new[] { "RL", "LR", "UD", "DU" })
            {
                var candidate = new ClearProof { Moves = detour + proof.Moves };
                if (ClearProofVerifier.Verify(d, candidate).Valid)
                {
                    other = candidate;
                    break;
                }
            }

            Assert.IsNotNull(other, "no valid detour proof found");
            ImportResult a = Import(ShareEnvelope.Build(d, proof), new MemoryDungeonStorage());
            ImportResult b = Import(ShareEnvelope.Build(d, other), new MemoryDungeonStorage());
            Assert.IsTrue(a.Ok);
            Assert.IsTrue(b.Ok, b.Error.ToString());
            Assert.AreEqual(a.Key, b.Key);

            DungeonData changed = DungeonLoader.Load(DungeonWriter.Write(d).Replace("\"name\": \"" + d.Name + "\"", "\"name\": \"changed\"")).Data;
            Assert.IsNotNull(changed);
            Assert.AreNotEqual(ShareEnvelope.ContentHash(d), ShareEnvelope.ContentHash(changed));
        }

        [Test]
        public void ContentHash_MatchesAnIndependentSha256OfTheCanonicalJson()
        {
            DungeonData d = Load("basic_key.json");
            string hash = ShareEnvelope.ContentHash(d);
            Assert.AreEqual(64, hash.Length);
            Assert.AreEqual(hash.ToLowerInvariant(), hash);
            byte[] expected;
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                expected = sha.ComputeHash(new UTF8Encoding(false).GetBytes(DungeonWriter.Write(d)));
            }

            Assert.AreEqual(BitConverter.ToString(expected).Replace("-", string.Empty).ToLowerInvariant(), hash);
        }

        // ---- 형식과 인코딩 거부 ----

        public static IEnumerable<TestCaseData> FormatRejects()
        {
            yield return new TestCaseData(null, ShareError.UnknownFormat).SetName("null");
            yield return new TestCaseData("", ShareError.UnknownFormat).SetName("empty");
            yield return new TestCaseData("   \n", ShareError.UnknownFormat).SetName("whitespace");
            yield return new TestCaseData("hello", ShareError.UnknownFormat).SetName("plain text");
            yield return new TestCaseData("DBV2:AAAA", ShareError.UnknownFormat).SetName("wrong prefix version");
            yield return new TestCaseData("[]", ShareError.UnknownFormat).SetName("json array");
            yield return new TestCaseData("DBV1:", ShareError.BadEncoding).SetName("code with no body");
            yield return new TestCaseData("DBV1:A", ShareError.BadEncoding).SetName("code with impossible length");
            yield return new TestCaseData("DBV1:AB+/", ShareError.BadEncoding).SetName("standard base64 characters");
            yield return new TestCaseData("DBV1:AB==", ShareError.BadEncoding).SetName("padding");
            yield return new TestCaseData("DBV1:!!!!", ShareError.BadEncoding).SetName("bad characters");
            yield return new TestCaseData("DBV1:AAAA", ShareError.BadEncoding).SetName("valid base64 but not gzip");
            yield return new TestCaseData("DBV1:" + new string('A', ShareLimits.MaxShareCodeChars), ShareError.TooLarge).SetName("code too long");
            yield return new TestCaseData("{\"a\":\"" + new string('x', ShareLimits.MaxShareBytes) + "\"}", ShareError.TooLarge).SetName("json too large");
            yield return new TestCaseData("{" + new string(' ', ShareLimits.MaxShareCodeChars + 1), ShareError.TooLarge).SetName("whitespace padded");
            yield return new TestCaseData("{\"a\":\"" + new string('한', ShareLimits.MaxShareBytes / 3 + 10) + "\"}", ShareError.TooLarge).SetName("multibyte json too large");
            yield return new TestCaseData(GzipBomb(100 * 1024 * 1024), ShareError.TooLarge).SetName("gzip bomb");
        }

        [TestCaseSource("FormatRejects")]
        public void Import_RejectsMalformedInput_WithoutTouchingTheStorage(string text, ShareError expected)
        {
            var target = new MemoryDungeonStorage();
            ImportResult r = Import(text, target);
            Assert.AreEqual(expected, r.Error);
            Assert.IsNull(r.Key);
            Assert.AreEqual(string.Empty, Snapshot(target));
        }

        [Test]
        public void Decode_Bomb_StopsAtTheLimit()
        {
            string code = GzipBomb(100 * 1024 * 1024);
            Assert.Less(code.Length, ShareLimits.MaxShareCodeChars, "the bomb must be a small code to be a bomb");
            string json;
            Assert.AreEqual(ShareError.TooLarge, ShareCodec.TryDecode(code, out json));
            Assert.IsNull(json);
        }

        [Test]
        public void Decode_NonUtf8Payload_IsBadEncoding()
        {
            using (var ms = new MemoryStream())
            {
                using (var gz = new GZipStream(ms, CompressionLevel.Optimal, true))
                {
                    gz.Write(new byte[] { 0xFF, 0xFE, 0xC3 }, 0, 3);
                }

                string code = ShareLimits.CodePrefix + Convert.ToBase64String(ms.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
                string json;
                Assert.AreEqual(ShareError.BadEncoding, ShareCodec.TryDecode(code, out json));
            }
        }

        [Test]
        public void Encode_Decode_IsLossless_ForUnicode()
        {
            string text = "{\"a\": \"한글 \\n 😀\"}";
            string back;
            Assert.AreEqual(ShareError.None, ShareCodec.TryDecode(ShareCodec.Encode(text), out back));
            Assert.AreEqual(text, back);
        }

        // ---- 봉투 거부 ----

        public static IEnumerable<TestCaseData> EnvelopeRejects()
        {
            string good = EnvelopeOf("basic_key.json");
            yield return new TestCaseData("{bad", ShareError.BadEnvelope).SetName("broken json");
            yield return new TestCaseData("{}", ShareError.BadEnvelope).SetName("empty object");
            yield return new TestCaseData(Mutate(good, o => o["extra"] = 1), ShareError.BadEnvelope).SetName("unknown field");
            yield return new TestCaseData(Mutate(good, o => o["schemaVersion"] = 2), ShareError.BadEnvelope).SetName("version 2");
            yield return new TestCaseData(Mutate(good, o => o["schemaVersion"] = "1"), ShareError.BadEnvelope).SetName("version as string");
            yield return new TestCaseData(Mutate(good, o => o.Remove("dungeon")), ShareError.BadEnvelope).SetName("no dungeon");
            yield return new TestCaseData(Mutate(good, o => o.Remove("proof")), ShareError.BadEnvelope).SetName("no proof");
            yield return new TestCaseData(Mutate(good, o => o["dungeon"] = "text"), ShareError.BadEnvelope).SetName("dungeon not an object");
            yield return new TestCaseData(Mutate(good, o => o["proof"] = new JArray()), ShareError.BadEnvelope).SetName("proof not an object");
            yield return new TestCaseData(Mutate(good, o => ((JObject)o["proof"])["extra"] = 1), ShareError.BadEnvelope).SetName("proof unknown field");
            yield return new TestCaseData(good.Replace("\"schemaVersion\"", "\"schemaVersion\": 1, \"schemaVersion\""), ShareError.BadEnvelope).SetName("duplicate key");
        }

        [TestCaseSource("EnvelopeRejects")]
        public void Import_RejectsBadEnvelope(string text, ShareError expected)
        {
            var target = new MemoryDungeonStorage();
            Assert.AreEqual(expected, Import(text, target).Error);
            Assert.AreEqual(string.Empty, Snapshot(target));
            Assert.AreEqual(expected, Import(ShareCodec.Encode(text), target).Error, "same text as a code");
        }

        // ---- 던전 거부 ----

        public static IEnumerable<TestCaseData> DungeonRejects()
        {
            string good = EnvelopeOf("basic_key.json");
            yield return new TestCaseData(Mutate(good, o => ((JObject)o["dungeon"])["zzz"] = 1)).SetName("dungeon unknown field");
            yield return new TestCaseData(Mutate(good, o => ((JObject)o["dungeon"]).Remove("start"))).SetName("dungeon missing start");
            yield return new TestCaseData(Mutate(good, o => ((JObject)o["dungeon"])["schemaVersion"] = 99)).SetName("dungeon version 99");
            yield return new TestCaseData(Mutate(good, o => ((JObject)o["dungeon"])["rooms"] = new JArray())).SetName("dungeon no rooms");
            yield return new TestCaseData(Mutate(good, o => ((JObject)o["dungeon"])["name"] = new string('x', DungeonLimits.MaxNameLength + 1))).SetName("dungeon name too long");
        }

        [Test]
        public void Import_DeepNesting_IsStoppedByTheEnvelopeScan()
        {
            // 깊이 한도는 봉투 읽기(스캔) 단계에서 걸린다. 트리를 만들기 전이라 아주 깊은 입력도 안전하다.
            string good = EnvelopeOf("basic_key.json");
            string deep = Mutate(good, o =>
            {
                JToken cursor = o;
                for (int i = 0; i < 40; i++)
                {
                    var next = new JObject();
                    ((JObject)cursor)["a"] = next;
                    cursor = next;
                }
            });
            var target = new MemoryDungeonStorage();
            Assert.AreEqual(ShareError.BadEnvelope, Import(deep, target).Error);
            Assert.AreEqual(string.Empty, Snapshot(target));

            string veryDeep = "{\"schemaVersion\":1,\"dungeon\":" + new string('[', 20000) + new string(']', 20000) + "}";
            Assert.AreEqual(ShareError.BadEnvelope, Import(veryDeep, target).Error);
        }

        [TestCaseSource("DungeonRejects")]
        public void Import_RejectsInvalidDungeon(string text)
        {
            var target = new MemoryDungeonStorage();
            ImportResult r = Import(text, target);
            Assert.AreEqual(ShareError.InvalidDungeon, r.Error);
            Assert.IsTrue(r.ReadErrors.Count + r.ValidationErrors.Count > 0, "details must be exposed");
            Assert.AreEqual(string.Empty, Snapshot(target));
        }

        public static IEnumerable<string> UnsolvableSamples()
        {
            return new[] { "unreachable_goal.json", "missing_key.json", "key_deadlock.json", "switch_cycle.json", "block_deadlock.json", "bomb_missing.json", "one_way_trap.json" };
        }

        [TestCaseSource("UnsolvableSamples")]
        public void Import_RejectsUnsolvableDungeon_EvenWithAPlausibleProof(string sample)
        {
            DungeonData d = Load(sample);
            foreach (string moves in new[] { "R", "RRRR", "RDLUF" })
            {
                var target = new MemoryDungeonStorage();
                ImportResult r = Import(ShareEnvelope.Build(d, new ClearProof { Moves = moves }), target);
                Assert.AreEqual(ShareError.NotSolvable, r.Error, sample);
                Assert.AreEqual(string.Empty, Snapshot(target));
            }
        }

        // ---- 증명 거부 ----

        [Test]
        public void Import_RejectsProofsThatDoNotClear()
        {
            DungeonData d = Load("two_keys.json");
            ClearProof good = ProofFor(d);
            DungeonData other = Load("basic_key.json");
            ClearProof otherProof = ProofFor(other);

            var cases = new Dictionary<string, ClearProof>
            {
                { "empty-ish single move", new ClearProof { Moves = "R" } },
                { "first move changed", new ClearProof { Moves = (good.Moves[0] == 'U' ? "D" : "U") + good.Moves.Substring(1) } },
                { "truncated", new ClearProof { Moves = good.Moves.Substring(0, good.Moves.Length - 1) } },
                { "trailing moves", new ClearProof { Moves = good.Moves + "R" } },
                { "another dungeon's proof", otherProof },
                { "all interact", new ClearProof { Moves = new string('F', 50) } }
            };

            foreach (KeyValuePair<string, ClearProof> c in cases)
            {
                if (c.Key == "another dungeon's proof" && ClearProofVerifier.Verify(d, c.Value).Valid)
                {
                    continue; // 우연히 두 던전을 모두 푸는 기록이면 시험 대상이 아니다.
                }

                var target = new MemoryDungeonStorage();
                ImportResult r = Import(ShareEnvelope.Build(d, c.Value), target);
                Assert.AreEqual(ShareError.NotCleared, r.Error, c.Key);
                Assert.AreEqual(string.Empty, Snapshot(target), c.Key);
            }
        }

        [Test]
        public void Import_ProofWithInvalidCharactersOrTooManyMoves_IsRejected()
        {
            string good = EnvelopeOf("basic_key.json");
            string bad = Mutate(good, o => ((JObject)o["proof"])["moves"] = "RRXZ");
            Assert.AreEqual(ShareError.NotCleared, Import(bad, new MemoryDungeonStorage()).Error);

            string many = Mutate(good, o => ((JObject)o["proof"])["moves"] = new string('R', ClearProof.MaxMoves + 1));
            ShareError e = Import(many, new MemoryDungeonStorage()).Error;
            Assert.That(e, Is.EqualTo(ShareError.NotCleared).Or.EqualTo(ShareError.BadEnvelope).Or.EqualTo(ShareError.TooLarge));

            string escaped = Mutate(good, o => ((JObject)o["proof"])["moves"] = "R\\u0000L");
            Assert.AreNotEqual(ShareError.None, Import(escaped, new MemoryDungeonStorage()).Error);
        }

        [Test]
        public void Import_DungeonIdWithPathCharacters_NeverLeaksIntoTheKey()
        {
            DungeonData d = Load("basic_key.json");
            string env = ShareEnvelope.Build(d, ProofFor(d));
            string evil = Mutate(env, o => ((JObject)o["dungeon"])["id"] = "../../evil");
            var target = new MemoryDungeonStorage();
            ImportResult r = Import(evil, target);
            if (r.Ok)
            {
                Assert.IsTrue(StorageKey.IsValid(r.Key));
                Assert.That(r.Key, Does.Not.Contain("."));
                Assert.AreEqual(1, target.List(StorageKind.Imported).Count);
            }
            else
            {
                Assert.AreEqual(ShareError.InvalidDungeon, r.Error);
                Assert.AreEqual(string.Empty, Snapshot(target));
            }
        }

        [Test]
        public void Import_FailingStorage_ReportsStorageFailed()
        {
            var target = new MemoryDungeonStorage { FailWrites = true };
            Assert.AreEqual(ShareError.StorageFailed, Import(EnvelopeOf("basic_key.json"), target).Error);
            Assert.AreEqual(string.Empty, Snapshot(target));
        }

        [Test]
        public void Import_NullStorageOrClock_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => ShareImporter.Import("x", null, Clock()));
            Assert.Throws<ArgumentNullException>(() => ShareImporter.Import("x", new MemoryDungeonStorage(), null));
        }

        // ---- 내보내기 ----

        [Test]
        public void Export_RejectsBadKeysAndMissingEntries()
        {
            var s = new MemoryDungeonStorage();
            Assert.AreEqual(ShareError.InvalidId, ShareExporter.Export(s, "../x", Clock()).Error);
            Assert.AreEqual(ShareError.InvalidId, ShareExporter.Export(s, null, Clock()).Error);
            Assert.AreEqual(ShareError.NotFound, ShareExporter.Export(s, "nope", Clock()).Error);
        }

        [Test]
        public void Export_DoesNotChangeTheStorage()
        {
            DungeonData d = Load("basic_key.json");
            MemoryDungeonStorage s = SavedStorage(d, ProofFor(d));
            string before = Snapshot(s);
            Assert.IsTrue(ShareExporter.Export(s, "k1", Clock()).Ok);
            Assert.AreEqual(before, Snapshot(s));
        }

        [Test]
        public void Export_RechecksTheSavedFile_TamperedDungeonOrProofIsRefused()
        {
            DungeonData d = Load("two_keys.json");
            ClearProof proof = ProofFor(d);

            // 증명이 없는 저장 파일(저장소 구현 밖에서 지워진 경우)은 내보낼 수 없다.
            var noProof = new MemoryDungeonStorage();
            noProof.TryWrite(StorageKind.Saved, "k1", DungeonWriter.Write(d), "{\"schemaVersion\":1,\"moves\":\"\"}");
            Assert.AreEqual(ShareError.NotCleared, ShareExporter.Export(noProof, "k1", Clock()).Error);

            // 던전을 다른 던전으로 바꿔치기: 증명이 안 맞는다.
            DungeonData other = Load("basic_key.json");
            MemoryDungeonStorage swapped = SavedStorage(other, proof);
            Assert.AreNotEqual(ShareError.None, ShareExporter.Export(swapped, "k1", Clock()).Error);

            // 깨진 던전 파일.
            var broken = new MemoryDungeonStorage();
            broken.TryWrite(StorageKind.Saved, "k1", "{\"nope\": 1}", ClearProofJson.Write(proof));
            Assert.AreEqual(ShareError.InvalidDungeon, ShareExporter.Export(broken, "k1", Clock()).Error);

            // 풀 수 없는 던전.
            DungeonData hopeless = Load("unreachable_goal.json");
            MemoryDungeonStorage unsolvable = SavedStorage(hopeless, new ClearProof { Moves = "R" });
            Assert.AreEqual(ShareError.NotSolvable, ShareExporter.Export(unsolvable, "k1", Clock()).Error);
        }

        // ---- 저장소 종류 ----

        [Test]
        public void MemoryStorage_ImportedKind_RequiresAProof_AndIsSeparate()
        {
            var s = new MemoryDungeonStorage();
            Assert.IsFalse(s.TryWrite(StorageKind.Imported, "i1", "{}", null));
            Assert.IsTrue(s.TryWrite(StorageKind.Imported, "i1", "{}", "{}"));
            Assert.AreEqual(1, s.List(StorageKind.Imported).Count);
            Assert.AreEqual(0, s.List(StorageKind.Saved).Count);
            Assert.AreEqual(0, s.List(StorageKind.Draft).Count);
            Assert.IsTrue(s.Delete(StorageKind.Imported, "i1"));
            Assert.AreEqual(0, s.List(StorageKind.Imported).Count);
        }

        // ---- 무작위 변이 (시드 고정) ----

        private static void AssertOutcomeIsSafe(string text)
        {
            var target = new MemoryDungeonStorage();
            ImportResult r = null;
            Assert.DoesNotThrow(() => r = Import(text, target));
            if (!r.Ok)
            {
                Assert.AreEqual(string.Empty, Snapshot(target), "a rejected input changed the storage");
                return;
            }

            // 받아들인 것은 모두 검증, 솔버, 증명을 다시 통과해야 한다.
            string json;
            string proofJson;
            Assert.IsTrue(target.TryRead(StorageKind.Imported, r.Key, out json, out proofJson));
            DungeonLoadResult loaded = DungeonLoader.Load(json);
            Assert.IsTrue(loaded.Success);
            ClearProof proof;
            ProofReadError pe;
            Assert.IsTrue(ClearProofJson.TryRead(proofJson, out proof, out pe));
            Assert.IsTrue(ClearProofVerifier.Verify(loaded.Data, proof).Valid);
            Assert.AreNotEqual(SolveStatus.Unsolvable, DungeonSolver.Solve(loaded.Data, new SolverOptions(), Clock()).Status);
        }

        [Test]
        public void Fuzz_MutatedCodes_NeverThrow_AndAcceptedOnesAreFullyVerified()
        {
            string code = ShareCodec.Encode(EnvelopeOf("two_keys.json"));
            string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_+/=!";
            var rng = new SplitMixRandom(20261127);
            for (int i = 0; i < 1000; i++)
            {
                var sb = new StringBuilder(code);
                int edits = rng.NextInt(1, 4);
                for (int k = 0; k < edits; k++)
                {
                    int pos = rng.NextInt(ShareLimits.CodePrefix.Length, sb.Length);
                    switch (rng.NextInt(0, 3))
                    {
                        case 0:
                            sb[pos] = alphabet[rng.NextInt(0, alphabet.Length)];
                            break;
                        case 1:
                            sb.Remove(pos, 1);
                            break;
                        default:
                            sb.Insert(pos, alphabet[rng.NextInt(0, alphabet.Length)]);
                            break;
                    }
                }

                AssertOutcomeIsSafe(sb.ToString());
            }
        }

        [Test]
        public void Fuzz_MutatedEnvelopes_NeverThrow_AndAcceptedOnesAreFullyVerified()
        {
            string env = EnvelopeOf("two_keys.json");
            var rng = new SplitMixRandom(20261128);
            int accepted = 0;
            for (int i = 0; i < 1000; i++)
            {
                var sb = new StringBuilder(env);
                int edits = rng.NextInt(1, 4);
                for (int k = 0; k < edits; k++)
                {
                    int pos = rng.NextInt(0, sb.Length);
                    switch (rng.NextInt(0, 3))
                    {
                        case 0:
                            sb[pos] = (char)rng.NextInt(32, 127);
                            break;
                        case 1:
                            sb.Remove(pos, 1);
                            break;
                        default:
                            sb.Insert(pos, (char)rng.NextInt(32, 127));
                            break;
                    }
                }

                string text = sb.ToString();
                AssertOutcomeIsSafe(text);
                if (Import(text, new MemoryDungeonStorage()).Ok)
                {
                    accepted++;
                }
            }

            Assert.Less(accepted, 1000, "mutations should be able to break the envelope");
        }
    }
}
