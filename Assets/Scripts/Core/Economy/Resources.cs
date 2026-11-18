using System;

namespace DBV.Core.Economy
{
    public enum ResourceType
    {
        Wood = 0,
        Stone = 1,
        Gold = 2
    }

    /// <summary>자원 수량 벡터(불변). 정수 long. 연산은 checked로 오버플로를 예외로 만든다.</summary>
    public readonly struct Resources : IEquatable<Resources>
    {
        public readonly long Wood;
        public readonly long Stone;
        public readonly long Gold;

        public Resources(long wood, long stone, long gold)
        {
            Wood = wood;
            Stone = stone;
            Gold = gold;
        }

        public static Resources Zero => new Resources(0, 0, 0);

        public static Resources Of(ResourceType type, long amount)
        {
            switch (type)
            {
                case ResourceType.Wood: return new Resources(amount, 0, 0);
                case ResourceType.Stone: return new Resources(0, amount, 0);
                case ResourceType.Gold: return new Resources(0, 0, amount);
                default: throw new ArgumentOutOfRangeException(nameof(type));
            }
        }

        public long Get(ResourceType type)
        {
            switch (type)
            {
                case ResourceType.Wood: return Wood;
                case ResourceType.Stone: return Stone;
                case ResourceType.Gold: return Gold;
                default: throw new ArgumentOutOfRangeException(nameof(type));
            }
        }

        public bool IsZero => Wood == 0 && Stone == 0 && Gold == 0;
        public bool HasNegative => Wood < 0 || Stone < 0 || Gold < 0;

        /// <summary>모든 자원에서 this가 other 이상이면 true.</summary>
        public bool Covers(Resources other)
        {
            return Wood >= other.Wood && Stone >= other.Stone && Gold >= other.Gold;
        }

        public static Resources operator +(Resources a, Resources b)
        {
            return new Resources(checked(a.Wood + b.Wood), checked(a.Stone + b.Stone), checked(a.Gold + b.Gold));
        }

        public static Resources operator -(Resources a, Resources b)
        {
            return new Resources(checked(a.Wood - b.Wood), checked(a.Stone - b.Stone), checked(a.Gold - b.Gold));
        }

        public static Resources operator *(Resources a, long k)
        {
            return new Resources(checked(a.Wood * k), checked(a.Stone * k), checked(a.Gold * k));
        }

        public bool Equals(Resources other)
        {
            return Wood == other.Wood && Stone == other.Stone && Gold == other.Gold;
        }

        public override bool Equals(object obj)
        {
            return obj is Resources r && Equals(r);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (int)(Wood * 397 ^ Stone * 31 ^ Gold);
            }
        }

        public static bool operator ==(Resources a, Resources b) { return a.Equals(b); }
        public static bool operator !=(Resources a, Resources b) { return !a.Equals(b); }

        public override string ToString()
        {
            return "W" + Wood + "/S" + Stone + "/G" + Gold;
        }
    }
}
