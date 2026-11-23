namespace DBV.Core.Dungeon
{
    /// <summary>던전 JSON을 읽는 중 발생하는 오류 종류. docs/specs/_archive/m1-dungeon-core.md §4.</summary>
    public enum ReadErrorCode
    {
        FileTooLarge,
        InvalidJson,
        DepthExceeded,
        NotAnObject,
        UnknownField,
        DuplicateField,
        MissingField,
        WrongFieldType,
        UnknownEntityType,
        UnknownGoalType
    }

    /// <summary>코드와 위치(경로)를 가진 읽기 오류. 경로 예: rooms[0].entities[2].pos</summary>
    public readonly struct ReadError
    {
        public ReadErrorCode Code { get; }
        public string Path { get; }
        public string Message { get; }

        public ReadError(ReadErrorCode code, string path, string message)
        {
            Code = code;
            Path = path;
            Message = message;
        }

        public override string ToString()
        {
            return Code + " @ " + Path + ": " + Message;
        }
    }
}
