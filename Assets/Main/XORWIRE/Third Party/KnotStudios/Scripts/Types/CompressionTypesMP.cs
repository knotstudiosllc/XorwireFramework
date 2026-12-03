#if MEMORY_PACK // Add the scripting define MEMORY_PACK to your project settings to access MemoryPackable version of the compression types.
using System;
using UnityEngine;
using MemoryPack;
using KnotStudios.Util;

namespace KnotStudios.Compression.MemoryPack
{
    /// <summary>
    /// Compresses a regular float based color into 3 bytes. 1 byte per color.
    /// </summary>
    [MemoryPackable]
    public partial struct BColor
    {
        public byte Red;
        public byte Green;
        public byte Blue;

        public BColor(Color c)
        {
            Red = (byte)(Mathf.Clamp01(c.r) * 255);
            Green = (byte)(Mathf.Clamp01(c.g) * 255);
            Blue = (byte)(Mathf.Clamp01(c.b) * 255);
        }

        public readonly Color ToColor()
        {
            return new Color(Red / 255f, Green / 255f, Blue / 255f);
        }

        public override readonly string ToString()
        {
            return $"R:{Red} G:{Green} B:{Blue}";
        }

        public static implicit operator Color(BColor bColor) => bColor.ToColor();
        public static implicit operator BColor(Color color) => new(color);

        public static bool operator ==(BColor a, BColor b)
        {
            return a.Red == b.Red && a.Green == b.Green && a.Blue == b.Blue;
        }

        public static bool operator !=(BColor a, BColor b)
        {
            return !(a == b);
        }

        public override readonly bool Equals(object obj)
        {
            return obj is BColor other && this == other;
        }

        public override readonly int GetHashCode()
        {
            return HashCode.Combine(Red, Green, Blue);
        }
    }

    /* // Fixed strings are incompatible with MemoryPack
    /// <summary>
    /// A string with a max length of 16 to prevent string data abuse.
    /// </summary>
    [MemoryPackable]
    public partial struct FixedString16
    {
        public char[] Chars;
        public const int MaxLength = 16;

        public FixedString16(string chars)
        {
            Chars = new char[MaxLength];
            if (chars.IsNull())
                return;

            int len = Math.Min(chars.Length, MaxLength);
            for (int i = 0; i < len; i++)
                Chars[i] = chars[i];
        }

        public static FixedString16 Empty
        {
            get
            {
                return new FixedString16
                {
                    Chars = new char[MaxLength]
                };
            }
        }

        public override readonly string ToString()
        {
            if(Chars == null)
                return string.Empty;

            int len = 0;
            while (len < Chars.Length && Chars[len] != '\0')
                len++;

            if (len == 0)
                return string.Empty;

            return new string(Chars, 0, len);
        }

        public static implicit operator FixedString16(string s) => new(s);
        public static implicit operator string(FixedString16 s) => s.ToString();
    }

    /// <summary>
    /// A string with a max length of 32 to prevent string data abuse.
    /// </summary>
    [MemoryPackable]
    public partial struct FixedString32
    {
        public char[] Chars;
        public const int MaxLength = 32;

        public FixedString32(string chars)
        {
            Chars = new char[MaxLength];
            if (string.IsNullOrEmpty(chars))
                return;

            int len = Math.Min(chars.Length, MaxLength);
            for (int i = 0; i < len; i++)
                Chars[i] = chars[i];
        }

        public static FixedString32 Empty
        {
            get
            {
                return new FixedString32
                {
                    Chars = new char[MaxLength]
                };
            }
        }

        public override readonly string ToString()
        {
            if(Chars == null)
                return string.Empty;

            int len = 0;
            while (len < Chars.Length && Chars[len] != '\0')
                len++;

            if (len == 0)
                return string.Empty;

            return new string(Chars, 0, len);
        }
        
        public static implicit operator FixedString32(string s) => new(s);
        public static implicit operator string(FixedString32 s) => s.ToString();
    }

    /// <summary>
    /// A string with a max length of 64 to prevent string data abuse.
    /// </summary>
    [MemoryPackable]
    public partial struct FixedString64
    {
        public char[] Chars;
        public const int MaxLength = 64;

        public FixedString64(string chars)
        {
            Chars = new char[MaxLength];
            if (string.IsNullOrEmpty(chars))
                return;

            int len = Math.Min(chars.Length, MaxLength);
            for (int i = 0; i < len; i++)
                Chars[i] = chars[i];
        }

        public static FixedString64 Empty
        {
            get
            {
                return new FixedString64
                {
                    Chars = new char[MaxLength]
                };
            }
        }

        public override readonly string ToString()
        {
            if(Chars == null)
                return string.Empty;

            int len = 0;
            while (len < Chars.Length && Chars[len] != '\0')
                len++;

            if (len == 0)
                return string.Empty;

            return new string(Chars, 0, len);
        }

        public static implicit operator FixedString64(string s) => new(s);
        public static implicit operator string(FixedString64 s) => s.ToString();
    }
    */

    /// <summary>
    /// A small integer replacement for item ids (as numbers). Goes up to 65535.
    /// </summary>
    [MemoryPackable]
    public partial struct ShortId
    {
        public ushort Id;

        public ShortId(int id)
        {
            Id = (ushort)Mathf.Clamp(id, 0, ushort.MaxValue);
        }

        public override readonly string ToString()
        {
            return Id.ToString();
        }

        public static implicit operator ushort(ShortId s) => s.Id;
        public static implicit operator int(ShortId s) => s.Id;
        public static implicit operator ShortId(int i) => new ShortId(i);
        public static implicit operator ShortId(ushort u) => new ShortId(u);
    }

    /// <summary>
    /// Converts a short string into 2 bytes for deterministic Ids.
    /// </summary>
    [MemoryPackable]
    public partial struct ShortHash
    {
        public ushort Value;

        public ShortHash(string text)
        {
            unchecked
            {
                const ushort FNV_PRIME = 109;
                ushort hash = 0;
                foreach (char c in text)
                    hash = (ushort)((hash ^ c) * FNV_PRIME);
                Value = hash;
            }
        }

        public static implicit operator string(ShortHash hash) => hash.Value.ToString("X4");
        public static implicit operator ShortHash(string str) => new(str);
    }

    /// <summary>
    /// Packs 8 booleans into 1 byte, saving data size by 8x.
    /// </summary>
    [MemoryPackable]
    public partial struct BoolPack
    {
        public byte Bits;

        public BoolPack(params bool[] values)
        {
            Bits = 0;
            for (int i = 0; i < Mathf.Min(8, values.Length); i++)
                if (values[i]) Bits |= (byte)(1 << i);
        }

        public readonly bool Get(int index)
        {
            if (index < 0 || index > 7)
                throw new System.ArgumentOutOfRangeException(nameof(index), "Index must be between 0 and 7.");
            return (Bits & (1 << index)) != 0;
        }

        public readonly bool[] GetArray()
        {
            bool[] arr = new bool[8];
            for (int i = 0; i < 8; i++)
                arr[i] = (Bits & (1 << i)) != 0;
            return arr;
        }

        public void Set(int index, bool value)
        {
            if (value) Bits |= (byte)(1 << index);
            else Bits &= (byte)~(1 << index);
        }

        public static implicit operator bool[](BoolPack pack) => pack.GetArray();
    }

    /// <summary>
    /// Compresses a vector 3 into a short based vector 3, 327.67 to -327.67
    /// </summary>
    [MemoryPackable]
    public partial struct ShortVector3
    {
        public short X, Y, Z;
        private const float Precision = 100f;

        public ShortVector3(Vector3 v)
        {
            X = (short)Mathf.Clamp(v.x * Precision, short.MinValue, short.MaxValue);
            Y = (short)Mathf.Clamp(v.y * Precision, short.MinValue, short.MaxValue);
            Z = (short)Mathf.Clamp(v.z * Precision, short.MinValue, short.MaxValue);
        }

        public readonly Vector3 ToVector3() => new(X / Precision, Y / Precision, Z / Precision);
        public static implicit operator Vector3(ShortVector3 v) => v.ToVector3();
        public static implicit operator ShortVector3(Vector3 v) => new(v);
    }

    /// <summary>
    /// Packed quaternion. Use for high precision while still balancing data compression.
    /// </summary>
    [MemoryPackable]
    public partial struct ShortQuaternion
    {
        public short X, Y, Z, W;
        private const float Scale = short.MaxValue;

        public ShortQuaternion(Quaternion q)
        {
            q.Normalize();
            X = (short)(q.x * Scale);
            Y = (short)(q.y * Scale);
            Z = (short)(q.z * Scale);
            W = (short)(q.w * Scale);
        }

        public readonly Quaternion ToQuaternion() =>
            new(X / Scale, Y / Scale, Z / Scale, W / Scale);

        public static implicit operator Quaternion(ShortQuaternion bq) => bq.ToQuaternion();
        public static implicit operator ShortQuaternion(Quaternion q) => new(q);
    }

    /// <summary>
    /// Packed euler angles. Use for high precision while still balancing data compression.
    /// </summary>
    [MemoryPackable]
    public partial struct ShortEuler
    {
        public short Pitch;
        public short Yaw;
        public short Roll;
        private const float Scale = 180f / short.MaxValue;

        public ShortEuler(Quaternion q)
        {
            var e = q.eulerAngles;
            Pitch = (short)(e.x / Scale);
            Yaw = (short)(e.y / Scale);
            Roll = (short)(e.z / Scale);
        }

        public readonly Quaternion ToQuaternion()
        {
            return Quaternion.Euler(
                Pitch * Scale,
                Yaw * Scale,
                Roll * Scale);
        }

        public static implicit operator Quaternion(ShortEuler e) => e.ToQuaternion();
        public static implicit operator ShortEuler(Quaternion q) => new(q);
    }

    /// <summary>
    /// Highly packed euler angles. Use for maximum data efficiency.
    /// </summary>
    [MemoryPackable]
    public partial struct ByteEuler
    {
        public byte Pitch;
        public byte Yaw;
        public byte Roll;

        public ByteEuler(Quaternion q)
        {
            var e = q.eulerAngles;
            Pitch = (byte)(e.x / 360f * 255f);
            Yaw = (byte)(e.y / 360f * 255f);
            Roll = (byte)(e.z / 360f * 255f);
        }

        public readonly Quaternion ToQuaternion()
        {
            return Quaternion.Euler(
                Pitch / 255f * 360f,
                Yaw / 255f * 360f,
                Roll / 255f * 360f);
        }

        public static implicit operator Quaternion(ByteEuler e) => e.ToQuaternion();
        public static implicit operator ByteEuler(Quaternion q) => new(q);
    }

    /// <summary>
    /// Simple packed transform
    /// </summary>
    [MemoryPackable]
    public partial struct PackedTransform
    {
        public ShortVector3 Position;
        public ShortQuaternion Rotation;
    }

    /// <summary>
    /// For ease of use to choose data packing aggressiveness.
    /// </summary>
    public static class PackedRotation
    {
        public static ShortQuaternion Pack(Quaternion q) => new(q);
        public static Quaternion Unpack(ShortQuaternion bq) => bq.ToQuaternion();

        public static ShortEuler PackShort(Quaternion q) => new(q);
        public static Quaternion Unpack(ShortEuler bq) => bq.ToQuaternion();

        public static ByteEuler PackByte(Quaternion q) => new(q);
        public static Quaternion Unpack(ByteEuler bq) => bq.ToQuaternion();
    }


    /// <summary>
    /// Packed time into uint (Unix Seconds)
    /// </summary>
    [MemoryPackable]
    public partial struct PackedTime
    {
        public uint UnixSeconds;

        public PackedTime(System.DateTime time) =>
            UnixSeconds = (uint)new System.DateTimeOffset(time).ToUnixTimeSeconds();

        public readonly System.DateTime ToDateTime() =>
            System.DateTimeOffset.FromUnixTimeSeconds(UnixSeconds).UtcDateTime;

        public static implicit operator System.DateTime(PackedTime time) => time.ToDateTime();
        public static implicit operator PackedTime(System.DateTime time) => new(time);
    }
}
#endif