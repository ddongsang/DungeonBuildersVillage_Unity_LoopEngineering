using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using DBV.Core.Dungeon;

namespace DBV.Core.Tests.Dungeon
{
    /// <summary>
    /// DungeonReader / DungeonWriter / DungeonLoader 테스트(docs/specs/_archive/m1-dungeon-core.md §5, §6).
    /// 샘플 파일 기반이며 순수 NUnit만 사용한다.
    /// </summary>
    public class DungeonReaderTests
    {
        private static IEnumerable<string> ValidSamples()
        {
            return SampleFiles.Valid();
        }

        private static IEnumerable<string> InvalidReadSamples()
        {
            return SampleFiles.InvalidRead();
        }

        private static IEnumerable<string> InvalidValidateSamples()
        {
            return SampleFiles.InvalidValidate();
        }

        private static string Minimal()
        {
            return SampleFiles.ReadValid("01_minimal.json");
        }

        private static DungeonData LoadValid(string name)
        {
            DungeonLoadResult r = DungeonLoader.Load(SampleFiles.ReadValid(name));
            Assert.That(r.Success, Is.True, name + ": " + string.Join("; ", r.ReadErrors.Select(e => e.ToString())) +
                string.Join("; ", r.ValidationErrors.Select(e => e.ToString())));
            return r.Data;
        }

        private static List<ReadError> ReadErrors(string json)
        {
            DungeonData data;
            List<ReadError> errors;
            bool ok = DungeonReader.TryRead(json, out data, out errors);
            Assert.That(ok, Is.False, "expected read failure");
            Assert.That(data, Is.Null);
            Assert.That(errors, Is.Not.Empty);
            return errors;
        }

        /// <summary>작은따옴표를 큰따옴표로 바꿔 JSON 조각을 읽기 쉽게 쓴다.</summary>
        private static string J(string s)
        {
            return s.Replace('\'', '"');
        }

        // ---- 정상 샘플 -------------------------------------------------------

        [TestCaseSource(nameof(ValidSamples))]
        public void Valid_sample_loads_and_passes_validator(string name)
        {
            DungeonData data = LoadValid(name);
            Assert.That(DungeonValidator.Validate(data), Is.Empty);
        }

        [TestCaseSource(nameof(ValidSamples))]
        public void Valid_sample_round_trips_model_and_text(string name)
        {
            DungeonData first = LoadValid(name);
            string text1 = DungeonWriter.Write(first);

            DungeonData second;
            List<ReadError> errors;
            Assert.That(DungeonReader.TryRead(text1, out second, out errors), Is.True, string.Join("; ", errors));
            string text2 = DungeonWriter.Write(second);

            Assert.That(text2, Is.EqualTo(text1), "Write -> Read -> Write text");
            AssertDeepEqual(first, second, "$");
        }

        [TestCaseSource(nameof(ValidSamples))]
        public void Valid_sample_write_is_deterministic(string name)
        {
            DungeonData data = LoadValid(name);
            Assert.That(DungeonWriter.Write(data), Is.EqualTo(DungeonWriter.Write(data)));
        }

        [TestCaseSource(nameof(ValidSamples))]
        public void Reader_never_throws_on_any_prefix_of_a_valid_sample(string name)
        {
            string json = SampleFiles.ReadValid(name);
            int completeLength = json.TrimEnd().Length;
            for (int len = 0; len <= json.Length; len++)
            {
                string prefix = json.Substring(0, len);
                DungeonData data = null;
                List<ReadError> errors = null;
                bool ok = false;
                Assert.DoesNotThrow(() => ok = DungeonReader.TryRead(prefix, out data, out errors),
                    name + " prefix length " + len);
                if (len < completeLength)
                {
                    Assert.That(ok, Is.False, name + " prefix length " + len);
                    Assert.That(errors, Is.Not.Empty);
                }
            }
        }

        [Test]
        public void Minimal_sample_text_matches_writer_output_exactly()
        {
            string file = Minimal().Replace("\r\n", "\n"); // git autocrlf로 CRLF가 되어도 비교가 같도록
            DungeonData data = LoadValid("01_minimal.json");
            Assert.That(DungeonWriter.Write(data), Is.EqualTo(file.TrimEnd('\n')));
        }

        [Test]
        public void Limit_boundary_sample_is_exactly_at_the_limits()
        {
            DungeonData data = LoadValid("04_limits_boundary.json");
            Assert.That(data.Rooms.Count, Is.EqualTo(DungeonLimits.MaxRooms));
            Assert.That(data.Name.Length, Is.EqualTo(DungeonLimits.MaxNameLength));
            Assert.That(data.Rooms[0].Size, Is.EqualTo(new GridSize(DungeonLimits.MaxRoomWidth, DungeonLimits.MaxRoomHeight)));
            Assert.That(data.Rooms[0].Entities.Count, Is.EqualTo(DungeonLimits.MaxEntitiesPerRoom));
        }

        [Test]
        public void Korean_name_with_quotes_survives_round_trip()
        {
            DungeonData data = LoadValid("03_korean_name.json");
            Assert.That(data.Name, Is.EqualTo("던전 빌더들의 마을 \"첫 번째\" 던전"));
            DungeonData again;
            List<ReadError> errors;
            Assert.That(DungeonReader.TryRead(DungeonWriter.Write(data), out again, out errors), Is.True);
            Assert.That(again.Name, Is.EqualTo(data.Name));
        }

        [Test]
        public void All_entity_types_are_covered_by_the_all_entities_sample()
        {
            DungeonData data = LoadValid("02_all_entities.json");
            var used = new HashSet<EntityType>(data.Rooms.SelectMany(r => r.Entities).Select(e => e.Type));
            foreach (EntityType t in Enum.GetValues(typeof(EntityType)))
            {
                if (t != EntityType.Unknown)
                {
                    Assert.That(used, Does.Contain(t), "entity type " + t + " missing from sample");
                }
            }
        }

        // ---- 비정상 샘플: 읽기 ------------------------------------------------

        [TestCaseSource(nameof(InvalidReadSamples))]
        public void Invalid_read_sample_gives_the_intended_code(string fileName)
        {
            var expected = (ReadErrorCode)Enum.Parse(typeof(ReadErrorCode), SampleFiles.ExpectedCode(fileName));
            List<ReadError> errors = ReadErrors(SampleFiles.ReadInvalid(fileName));
            Assert.That(errors.Select(e => e.Code).Distinct().ToList(), Is.EqualTo(new List<ReadErrorCode> { expected }),
                string.Join("; ", errors));
            Assert.That(errors.All(e => !string.IsNullOrEmpty(e.Path)), Is.True);
        }

        [TestCase("read_UnknownField_top.json", "cost")]
        [TestCase("read_UnknownField_room.json", "rooms[0].theme")]
        [TestCase("read_UnknownField_entity.json", "rooms[0].entities[0].hp")]
        [TestCase("read_UnknownField_params.json", "rooms[0].entities[0].params.color")]
        [TestCase("read_MissingField_name.json", "name")]
        [TestCase("read_DuplicateField_id.json", "id")]
        [TestCase("read_UnknownEntityType_laser.json", "rooms[0].entities[0].type")]
        [TestCase("read_UnknownGoalType_portal.json", "goal.type")]
        [TestCase("read_WrongFieldType_float.json", "rooms[0].size.w")]
        [TestCase("read_WrongFieldType_string.json", "schemaVersion")]
        [TestCase("read_WrongFieldType_null.json", "name")]
        [TestCase("read_WrongFieldType_oneway_string.json", "links[0].oneWay")]
        public void Invalid_read_sample_reports_the_exact_path(string fileName, string path)
        {
            List<ReadError> errors = ReadErrors(SampleFiles.ReadInvalid(fileName));
            Assert.That(errors.Select(e => e.Path), Does.Contain(path), string.Join("; ", errors));
        }

        [Test]
        public void Invalid_read_samples_exist_for_every_required_code()
        {
            var present = new HashSet<string>(SampleFiles.InvalidRead().Select(SampleFiles.ExpectedCode));
            foreach (ReadErrorCode code in Enum.GetValues(typeof(ReadErrorCode)))
            {
                // FileTooLarge와 DepthExceeded는 크기 때문에 테스트 코드에서 문자열을 생성한다.
                if (code == ReadErrorCode.FileTooLarge || code == ReadErrorCode.DepthExceeded)
                {
                    continue;
                }

                Assert.That(present, Does.Contain(code.ToString()), "no invalid sample for " + code);
            }
        }

        [Test]
        public void Reader_does_not_call_the_validator()
        {
            foreach (string name in SampleFiles.InvalidValidate())
            {
                DungeonData data;
                List<ReadError> errors;
                Assert.That(DungeonReader.TryRead(SampleFiles.ReadInvalid(name), out data, out errors), Is.True,
                    name + ": " + string.Join("; ", errors));
                Assert.That(data, Is.Not.Null);
            }
        }

        // ---- 비정상 샘플: 구조 검증(Load) -------------------------------------

        [TestCaseSource(nameof(InvalidValidateSamples))]
        public void Invalid_validate_sample_gives_the_intended_code_through_load(string fileName)
        {
            var expected = (ValidationCode)Enum.Parse(typeof(ValidationCode), SampleFiles.ExpectedCode(fileName));
            DungeonLoadResult r = DungeonLoader.Load(SampleFiles.ReadInvalid(fileName));
            Assert.That(r.Success, Is.False);
            Assert.That(r.Data, Is.Null);
            Assert.That(r.ReadErrors, Is.Empty);
            Assert.That(r.ValidationErrors.Select(e => e.Code), Does.Contain(expected), string.Join("; ", r.ValidationErrors));
        }

        [Test]
        public void Loader_returns_read_errors_and_skips_validation_when_reading_fails()
        {
            DungeonLoadResult r = DungeonLoader.Load("[]");
            Assert.That(r.Success, Is.False);
            Assert.That(r.ReadErrors.Select(e => e.Code), Is.EqualTo(new[] { ReadErrorCode.NotAnObject }));
            Assert.That(r.ValidationErrors, Is.Empty);
        }

        // ---- 크기, 깊이, 이상한 입력 ------------------------------------------

        [Test]
        public void File_over_the_byte_limit_is_rejected_before_parsing()
        {
            string json = "{" + new string(' ', DungeonLimits.MaxFileBytes) + "}";
            Assert.That(ReadErrors(json).Select(e => e.Code), Is.EqualTo(new[] { ReadErrorCode.FileTooLarge }));
        }

        [Test]
        public void File_size_limit_counts_utf8_bytes_not_characters()
        {
            // 한글 1자 = 3바이트. 글자 수는 한도보다 훨씬 적지만 바이트 수는 넘는다.
            string json = new string('가', DungeonLimits.MaxFileBytes / 3 + 1);
            Assert.That(json.Length, Is.LessThan(DungeonLimits.MaxFileBytes));
            Assert.That(ReadErrors(json).Select(e => e.Code), Is.EqualTo(new[] { ReadErrorCode.FileTooLarge }));
        }

        [Test]
        public void File_of_exactly_the_byte_limit_is_not_too_large()
        {
            string json = "{}" + new string(' ', DungeonLimits.MaxFileBytes - 2);
            Assert.That(Encoding.UTF8.GetByteCount(json), Is.EqualTo(DungeonLimits.MaxFileBytes));
            List<ReadError> errors = ReadErrors(json); // 필드가 없어 실패하지만 FileTooLarge는 아니다.
            Assert.That(errors.Select(e => e.Code), Has.None.EqualTo(ReadErrorCode.FileTooLarge));
            Assert.That(errors.Select(e => e.Code), Does.Contain(ReadErrorCode.MissingField));
        }

        [Test]
        public void Nesting_deeper_than_the_limit_is_rejected()
        {
            string json = "{\"a\":" + new string('[', DungeonLimits.MaxJsonDepth) + new string(']', DungeonLimits.MaxJsonDepth) + "}";
            Assert.That(ReadErrors(json).Select(e => e.Code), Is.EqualTo(new[] { ReadErrorCode.DepthExceeded }));
        }

        [Test]
        public void Nesting_exactly_at_the_limit_is_not_a_depth_error()
        {
            int arrays = DungeonLimits.MaxJsonDepth - 1; // 최상위 객체가 1단계
            string json = "{\"a\":" + new string('[', arrays) + new string(']', arrays) + "}";
            Assert.That(ReadErrors(json).Select(e => e.Code), Has.None.EqualTo(ReadErrorCode.DepthExceeded));
        }

        [Test]
        public void Extremely_deep_input_does_not_crash()
        {
            string json = new string('[', 100000);
            Assert.That(ReadErrors(json).Select(e => e.Code), Is.EqualTo(new[] { ReadErrorCode.DepthExceeded }));
        }

        [TestCase(null, ReadErrorCode.InvalidJson)]
        [TestCase("", ReadErrorCode.InvalidJson)]
        [TestCase("   \n", ReadErrorCode.InvalidJson)]
        [TestCase("{} x", ReadErrorCode.InvalidJson)]
        [TestCase("{ /* c */ }", ReadErrorCode.InvalidJson)]
        [TestCase("{'a': 1e999}", ReadErrorCode.InvalidJson)]
        [TestCase("null", ReadErrorCode.NotAnObject)]
        [TestCase("42", ReadErrorCode.NotAnObject)]
        [TestCase("'text'", ReadErrorCode.NotAnObject)]
        [TestCase("[{}]", ReadErrorCode.NotAnObject)]
        public void Odd_inputs_give_one_error_and_never_throw(string input, ReadErrorCode expected)
        {
            string json = input == null ? null : J(input);
            DungeonData data;
            List<ReadError> errors = null;
            bool ok = true;
            Assert.DoesNotThrow(() => ok = DungeonReader.TryRead(json, out data, out errors));
            Assert.That(ok, Is.False);
            Assert.That(errors.Select(e => e.Code), Does.Contain(expected), string.Join("; ", errors));
        }

        [TestCase("{\"a\": [1, 2,]}")]
        [TestCase("{\"a\": 1,\n}")]
        [TestCase("{'a': 1}")]
        [TestCase("{\"a\": 'x'}")]
        [TestCase("{a: 1}")]
        [TestCase("{\"a\": NaN}")]
        [TestCase("{\"a\": Infinity}")]
        [TestCase("{\"a\": [1,,2]}")]
        public void Non_strict_json_is_rejected_as_invalid_json(string json)
        {
            Assert.That(ReadErrors(json).Select(e => e.Code), Is.EqualTo(new[] { ReadErrorCode.InvalidJson }));
        }

        [Test]
        public void Comma_inside_a_string_is_not_a_trailing_comma()
        {
            string json = Minimal().Replace("\"min\"", "\"a,]\"");
            DungeonData data;
            List<ReadError> errors;
            Assert.That(DungeonReader.TryRead(json, out data, out errors), Is.True, string.Join("; ", errors));
            Assert.That(data.Name, Is.EqualTo("a,]"));
        }

        private static IEnumerable<TestCaseData> MutationCases()
        {
            // (원본 조각, 바꿀 조각, 기대 코드, 기대 경로) — 모두 01_minimal.json 에 적용한다.
            yield return new TestCaseData("'schemaVersion': 1", "'schemaVersion': 99999999999", ReadErrorCode.WrongFieldType, "schemaVersion").SetName("int_out_of_range");
            yield return new TestCaseData("'schemaVersion': 1", "'schemaVersion': 1e0", ReadErrorCode.WrongFieldType, "schemaVersion").SetName("exponent_is_not_integer");
            yield return new TestCaseData("'schemaVersion': 1", "'schemaVersion': true", ReadErrorCode.WrongFieldType, "schemaVersion").SetName("bool_for_int");
            yield return new TestCaseData("'schemaVersion': 1", "'schemaVersion': null", ReadErrorCode.WrongFieldType, "schemaVersion").SetName("null_for_int");
            yield return new TestCaseData("'name': 'min'", "'name': 7", ReadErrorCode.WrongFieldType, "name").SetName("number_for_string");
            yield return new TestCaseData("'name': 'min'", "'Name': 'min'", ReadErrorCode.MissingField, "name").SetName("keys_are_case_sensitive");
            yield return new TestCaseData("'author': { 'id': 'u1', 'name': 'a' }", "'author': []", ReadErrorCode.WrongFieldType, "author").SetName("array_for_object");
            yield return new TestCaseData("'entities': []", "'entities': {}", ReadErrorCode.WrongFieldType, "rooms[0].entities").SetName("object_for_array");
            yield return new TestCaseData("'start': { 'room': 'r1', 'pos': [1, 1] }", "'start': { 'room': 'r1', 'pos': [1] }", ReadErrorCode.WrongFieldType, "start.pos").SetName("pos_too_short");
            yield return new TestCaseData("'start': { 'room': 'r1', 'pos': [1, 1] }", "'start': { 'room': 'r1', 'pos': [1, 1, 1] }", ReadErrorCode.WrongFieldType, "start.pos").SetName("pos_too_long");
            yield return new TestCaseData("'start': { 'room': 'r1', 'pos': [1, 1] }", "'start': { 'room': 'r1', 'pos': [1, '1'] }", ReadErrorCode.WrongFieldType, "start.pos[1]").SetName("pos_string_element");
            yield return new TestCaseData("'###',", "5,", ReadErrorCode.WrongFieldType, "rooms[0].tiles[0]").SetName("number_for_tile_row");
            yield return new TestCaseData("'entities': []", "'entities': [{ 'id': 'e1', 'type': 5, 'pos': [1, 1] }]", ReadErrorCode.WrongFieldType, "rooms[0].entities[0].type").SetName("number_for_entity_type");
            yield return new TestCaseData("'entities': []", "'entities': [{ 'id': 'e1', 'type': 'switch', 'pos': [1, 1], 'params': null }]", ReadErrorCode.WrongFieldType, "rooms[0].entities[0].params").SetName("null_params");
            yield return new TestCaseData("'entities': []", "'entities': [{ 'id': 'e1', 'type': 'switch', 'pos': [1, 1], 'params': { 'targets': [1] } }]", ReadErrorCode.WrongFieldType, "rooms[0].entities[0].params.targets[0]").SetName("number_in_targets");
            yield return new TestCaseData("'entities': []", "'entities': [{ 'type': 'key_small', 'pos': [1, 1] }]", ReadErrorCode.MissingField, "rooms[0].entities[0].id").SetName("entity_without_id");
            yield return new TestCaseData("'goal': { 'room': 'r1', 'pos': [1, 1], 'type': 'exit' }", "'goal': { 'room': 'r1', 'pos': [1, 1] }", ReadErrorCode.MissingField, "goal.type").SetName("goal_without_type");
            yield return new TestCaseData("'links': []", "'links': [{ 'from': { 'room': 'r1', 'pos': [1, 1] } }]", ReadErrorCode.MissingField, "links[0].to").SetName("link_without_to");
            yield return new TestCaseData("'links': []", "'links': [null]", ReadErrorCode.WrongFieldType, "links[0]").SetName("null_link");
            yield return new TestCaseData("'links': []", "'links': [{ 'from': { 'room': 'r1', 'pos': [1, 1] }, 'to': { 'room': 'r1', 'pos': [1, 1] }, 'oneway': true }]", ReadErrorCode.UnknownField, "links[0].oneway").SetName("oneWay_is_case_sensitive");
            yield return new TestCaseData("'size': { 'w': 3, 'h': 3 }", "'size': { 'w': 3, 'h': 3, 'd': 1 }", ReadErrorCode.UnknownField, "rooms[0].size.d").SetName("unknown_in_size");
        }

        [TestCaseSource(nameof(MutationCases))]
        public void Mutated_minimal_sample_gives_the_intended_error(string from, string to, ReadErrorCode code, string path)
        {
            string source = Minimal();
            string f = J(from);
            Assert.That(source, Does.Contain(f), "mutation source not found in minimal sample");
            List<ReadError> errors = ReadErrors(source.Replace(f, J(to)));
            Assert.That(errors.Any(e => e.Code == code && e.Path == path), Is.True,
                "expected " + code + " @ " + path + " but got: " + string.Join("; ", errors));
        }

        [Test]
        public void Link_oneWay_true_and_false_are_both_accepted()
        {
            string link = "{ 'from': { 'room': 'r1', 'pos': [1, 1] }, 'to': { 'room': 'r1', 'pos': [2, 2] }, 'oneWay': ";
            foreach (bool value in new[] { true, false })
            {
                string json = Minimal().Replace(J("'links': []"), J("'links': [" + link + (value ? "true" : "false") + " }]"));
                DungeonData data;
                List<ReadError> errors;
                Assert.That(DungeonReader.TryRead(json, out data, out errors), Is.True, string.Join("; ", errors));
                Assert.That(data.Links[0].OneWay, Is.EqualTo(value));
            }
        }

        // ---- Writer ----------------------------------------------------------

        [Test]
        public void Writer_keeps_oneWay_only_when_true()
        {
            DungeonData data = LoadValid("05_oneway_links.json");
            Assert.That(data.Links.Select(l => l.OneWay), Is.EqualTo(new[] { true, false, false }));
            string text = DungeonWriter.Write(data);
            Assert.That(CountOf(text, "oneWay"), Is.EqualTo(1));
            Assert.That(text, Does.Contain("\"oneWay\": true"));
        }

        [Test]
        public void Writer_never_writes_cost_or_upkeep_or_empty_params()
        {
            foreach (string name in SampleFiles.Valid())
            {
                string text = DungeonWriter.Write(LoadValid(name));
                Assert.That(text, Does.Not.Contain("cost"), name);
                Assert.That(text, Does.Not.Contain("upkeep"), name);
            }

            string noParams = DungeonWriter.Write(LoadValid("01_minimal.json"));
            Assert.That(noParams, Does.Not.Contain("params"));

            string withEntities = DungeonWriter.Write(LoadValid("02_all_entities.json"));
            Assert.That(CountOf(withEntities, "\"params\""), Is.EqualTo(3)); // door_locked 2개 + switch 1개만 params를 가진다
        }

        [Test]
        public void Writer_uses_lf_two_space_indent_and_one_line_per_tile_row()
        {
            string text = DungeonWriter.Write(LoadValid("01_minimal.json"));
            Assert.That(text, Does.Not.Contain("\r"));
            Assert.That(text, Does.Contain("\n  \"schemaVersion\": 1,\n"));
            Assert.That(text, Does.Contain("\n        \"###\",\n        \"#.#\",\n        \"###\"\n"));
            Assert.That(text.StartsWith("{\n"), Is.True);
            Assert.That(text.EndsWith("}"), Is.True);
        }

        [Test]
        public void Writer_rejects_null_dungeon()
        {
            Assert.Throws<ArgumentNullException>(() => DungeonWriter.Write(null));
        }

        [Test]
        public void Writer_marks_an_undefined_entity_type_so_it_cannot_be_read_back_as_valid()
        {
            DungeonData data = LoadValid("02_all_entities.json");
            data.Rooms[0].Entities[0].Type = EntityType.Unknown;
            List<ReadError> errors = ReadErrors(DungeonWriter.Write(data));
            Assert.That(errors.Select(e => e.Code), Does.Contain(ReadErrorCode.UnknownEntityType));
        }

        // ---- ItemBomb / 이름 매핑 ---------------------------------------------

        [Test]
        public void ItemBomb_without_params_is_accepted_by_the_validator()
        {
            DungeonData data = LoadValid("01_minimal.json");
            data.Rooms[0].Entities.Add(new EntityData { Id = "b1", Type = EntityType.ItemBomb, Pos = new GridPos(1, 1) });
            Assert.That(DungeonValidator.Validate(data), Is.Empty);
        }

        [Test]
        public void ItemBomb_with_params_is_rejected_by_the_validator()
        {
            DungeonData data = LoadValid("01_minimal.json");
            data.Rooms[0].Entities.Add(new EntityData
            {
                Id = "b1",
                Type = EntityType.ItemBomb,
                Pos = new GridPos(1, 1),
                Params = new EntityParams { Targets = new List<string>() }
            });
            ValidationError[] errors = DungeonValidator.Validate(data).ToArray();
            Assert.That(errors.Select(e => e.Code), Is.EqualTo(new[] { ValidationCode.ParamsNotAllowed }));
            Assert.That(errors[0].Path, Is.EqualTo("rooms[0].entities[0].params"));
        }

        [Test]
        public void Item_bomb_json_type_maps_to_ItemBomb()
        {
            EntityType type;
            Assert.That(EntityTypeNames.TryParse("item_bomb", out type), Is.True);
            Assert.That(type, Is.EqualTo(EntityType.ItemBomb));
            Assert.That(EntityTypeNames.ToName(EntityType.ItemBomb), Is.EqualTo("item_bomb"));
        }

        [Test]
        public void Every_entity_type_has_a_unique_name_that_maps_back()
        {
            var seen = new HashSet<string>();
            foreach (EntityType t in Enum.GetValues(typeof(EntityType)))
            {
                if (t == EntityType.Unknown)
                {
                    Assert.That(EntityTypeNames.ToName(t), Is.Null);
                    continue;
                }

                string name = EntityTypeNames.ToName(t);
                Assert.That(name, Is.Not.Null.And.Not.Empty, t.ToString());
                Assert.That(seen.Add(name), Is.True, "duplicate name " + name);
                EntityType back;
                Assert.That(EntityTypeNames.TryParse(name, out back), Is.True);
                Assert.That(back, Is.EqualTo(t));
            }
        }

        [Test]
        public void Unknown_entity_and_goal_names_do_not_parse()
        {
            EntityType type;
            Assert.That(EntityTypeNames.TryParse("laser", out type), Is.False);
            Assert.That(EntityTypeNames.TryParse("KEY_SMALL", out type), Is.False);
            Assert.That(EntityTypeNames.TryParse(null, out type), Is.False);
            Assert.That(EntityTypeNames.ToName((EntityType)999), Is.Null);

            GoalType goal;
            Assert.That(GoalTypeNames.TryParse("exit", out goal), Is.True);
            Assert.That(goal, Is.EqualTo(GoalType.Exit));
            Assert.That(GoalTypeNames.TryParse("boss", out goal), Is.True);
            Assert.That(goal, Is.EqualTo(GoalType.Boss));
            Assert.That(GoalTypeNames.TryParse("portal", out goal), Is.False);
            Assert.That(GoalTypeNames.ToName(GoalType.Boss), Is.EqualTo("boss"));
        }

        [Test]
        public void New_limits_are_the_documented_values()
        {
            Assert.That(DungeonLimits.MaxFileBytes, Is.EqualTo(262144));
            Assert.That(DungeonLimits.MaxJsonDepth, Is.EqualTo(16));
        }

        // ---- RoomGraph -------------------------------------------------------

        [Test]
        public void RoomGraph_follows_one_way_links()
        {
            RoomGraph g = RoomGraph.Build(LoadValid("05_oneway_links.json"));
            Assert.That(g.RoomIds, Is.EqualTo(new[] { "r1", "r2", "r3", "r4" }));
            Assert.That(g.Neighbors("r1"), Is.EqualTo(new[] { "r2" }));
            Assert.That(g.Neighbors("r2"), Is.EqualTo(new[] { "r3" })); // r1->r2 는 일방통행이라 r2에서 r1로 못 간다
            Assert.That(g.Neighbors("r3"), Is.EqualTo(new[] { "r2" })); // r3 자기 링크는 이웃이 아니다
            Assert.That(g.Neighbors("r4"), Is.Empty);

            Assert.That(g.IsReachable("r1", "r3"), Is.True);
            Assert.That(g.IsReachable("r3", "r1"), Is.False);
            Assert.That(g.IsReachable("r2", "r2"), Is.True);
            Assert.That(g.IsReachable("r1", "r4"), Is.False);

            Assert.That(g.UnreachableRooms("r1"), Is.EqualTo(new[] { "r4" }));
            Assert.That(g.UnreachableRooms("r3"), Is.EqualTo(new[] { "r1", "r4" }));
        }

        [Test]
        public void RoomGraph_results_follow_rooms_order_not_link_order()
        {
            DungeonData data = LoadValid("05_oneway_links.json");
            data.Links = new List<LinkData>
            {
                Link("r4", "r3", false),
                Link("r2", "r3", false),
                Link("r1", "r3", false)
            };
            RoomGraph g = RoomGraph.Build(data);
            Assert.That(g.Neighbors("r3"), Is.EqualTo(new[] { "r1", "r2", "r4" }));
            Assert.That(g.UnreachableRooms("r1"), Is.Empty);
        }

        [Test]
        public void RoomGraph_works_for_a_dungeon_without_links()
        {
            RoomGraph g = RoomGraph.Build(LoadValid("01_minimal.json"));
            Assert.That(g.Neighbors("r1"), Is.Empty);
            Assert.That(g.UnreachableRooms("r1"), Is.Empty);
        }

        [Test]
        public void RoomGraph_rejects_unknown_room_ids_instead_of_ignoring_them()
        {
            RoomGraph g = RoomGraph.Build(LoadValid("05_oneway_links.json"));
            Assert.Throws<ArgumentException>(() => g.Neighbors("nope"));
            Assert.Throws<ArgumentException>(() => g.Neighbors(null));
            Assert.Throws<ArgumentException>(() => g.IsReachable("nope", "r1"));
            Assert.Throws<ArgumentException>(() => g.IsReachable("r1", "nope"));
            Assert.Throws<ArgumentException>(() => g.UnreachableRooms("nope"));
        }

        [Test]
        public void RoomGraph_build_rejects_broken_data()
        {
            Assert.Throws<ArgumentNullException>(() => RoomGraph.Build(null));

            DungeonData unknownLink = LoadValid("01_minimal.json");
            unknownLink.Links.Add(Link("r1", "zz", false));
            Assert.Throws<ArgumentException>(() => RoomGraph.Build(unknownLink));

            DungeonData duplicate = LoadValid("01_minimal.json");
            duplicate.Rooms.Add(duplicate.Rooms[0]);
            Assert.Throws<ArgumentException>(() => RoomGraph.Build(duplicate));

            DungeonData noRooms = LoadValid("01_minimal.json");
            noRooms.Rooms = null;
            Assert.Throws<ArgumentException>(() => RoomGraph.Build(noRooms));
        }

        // ---- 도우미 ----------------------------------------------------------

        private static LinkData Link(string from, string to, bool oneWay)
        {
            return new LinkData
            {
                From = new EndpointData { Room = from, Pos = new GridPos(0, 0) },
                To = new EndpointData { Room = to, Pos = new GridPos(0, 0) },
                OneWay = oneWay
            };
        }

        private static int CountOf(string text, string needle)
        {
            int count = 0;
            int i = 0;
            while ((i = text.IndexOf(needle, i, StringComparison.Ordinal)) >= 0)
            {
                count++;
                i += needle.Length;
            }

            return count;
        }

        /// <summary>public 필드를 재귀적으로 비교한다(모델은 단순 데이터 컨테이너).</summary>
        private static void AssertDeepEqual(object a, object b, string path)
        {
            if (a == null || b == null)
            {
                Assert.That(a == null && b == null, Is.True, path + ": one side is null");
                return;
            }

            Type t = a.GetType();
            Assert.That(b.GetType(), Is.EqualTo(t), path);
            if (t.IsPrimitive || t.IsEnum || a is string)
            {
                Assert.That(b, Is.EqualTo(a), path);
                return;
            }

            var la = a as IList;
            if (la != null)
            {
                var lb = (IList)b;
                Assert.That(lb.Count, Is.EqualTo(la.Count), path + ".Count");
                for (int i = 0; i < la.Count; i++)
                {
                    AssertDeepEqual(la[i], lb[i], path + "[" + i + "]");
                }

                return;
            }

            foreach (FieldInfo f in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                AssertDeepEqual(f.GetValue(a), f.GetValue(b), path + "." + f.Name);
            }
        }
    }
}
