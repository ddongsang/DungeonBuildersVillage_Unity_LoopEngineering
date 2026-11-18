using System.Collections.Generic;

namespace DBV.Core.Dungeon
{
    /// <summary>Load 결과. Success이면 Data가 있고, 아니면 ReadErrors 또는 ValidationErrors 중 하나가 비어 있지 않다.</summary>
    public sealed class DungeonLoadResult
    {
        public DungeonData Data;
        public List<ReadError> ReadErrors = new List<ReadError>();
        public List<ValidationError> ValidationErrors = new List<ValidationError>();

        public bool Success
        {
            get { return Data != null; }
        }
    }

    /// <summary>읽기(DungeonReader) 후 오류가 없으면 구조 검증(DungeonValidator)까지 수행한다.</summary>
    public static class DungeonLoader
    {
        public static DungeonLoadResult Load(string json)
        {
            var result = new DungeonLoadResult();
            DungeonData data;
            List<ReadError> readErrors;
            if (!DungeonReader.TryRead(json, out data, out readErrors))
            {
                result.ReadErrors = readErrors;
                return result;
            }

            List<ValidationError> validationErrors = DungeonValidator.Validate(data);
            if (validationErrors.Count > 0)
            {
                result.ValidationErrors = validationErrors;
                return result;
            }

            result.Data = data;
            return result;
        }
    }
}
