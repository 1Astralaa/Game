using System;
using System.Buffers.Binary;
using System.Text;
using Microsoft.Xna.Framework;

namespace DeepContract.Game.Net
{
    /// <summary>Writes a message into a reusable byte buffer (little-endian).</summary>
    public sealed class MsgWriter
    {
        public readonly byte[] Buffer;
        public int Length;

        public MsgWriter(int capacity) { Buffer = new byte[capacity]; }

        public MsgWriter Begin(MsgType type)
        {
            Length = 0;
            U8((byte)type);
            return this;
        }

        public Span<byte> Span => Buffer.AsSpan(0, Length);

        private void Ensure(int n)
        {
            if (Length + n > Buffer.Length) throw new InvalidOperationException("Net message too large");
        }

        public void U8(byte v) { Ensure(1); Buffer[Length++] = v; }
        public void Bool(bool v) => U8(v ? (byte)1 : (byte)0);
        public void I16(short v) { Ensure(2); BinaryPrimitives.WriteInt16LittleEndian(Buffer.AsSpan(Length), v); Length += 2; }
        public void I32(int v) { Ensure(4); BinaryPrimitives.WriteInt32LittleEndian(Buffer.AsSpan(Length), v); Length += 4; }
        public void F32(float v) { Ensure(4); BinaryPrimitives.WriteSingleLittleEndian(Buffer.AsSpan(Length), v); Length += 4; }
        public void Vec3(Vector3 v) { F32(v.X); F32(v.Y); F32(v.Z); }
        /// <summary>0..1 stored in one byte.</summary>
        public void Unit(float v) => U8((byte)(Math.Clamp(v, 0f, 1f) * 255f + 0.5f));

        public void Str(string s)
        {
            s ??= "";
            int n = Encoding.UTF8.GetByteCount(s);
            if (n > 1000) { s = s.Substring(0, 300); n = Encoding.UTF8.GetByteCount(s); }
            I16((short)n);
            Ensure(n);
            Encoding.UTF8.GetBytes(s, 0, s.Length, Buffer, Length);
            Length += n;
        }
    }

    /// <summary>Reads a received message. Reading past the end returns zeros (never throws).</summary>
    public sealed class MsgReader
    {
        public readonly byte[] Buffer;
        public int Length;
        public int Pos;

        public MsgReader(int capacity) { Buffer = new byte[capacity]; }

        public void Reset(int length) { Length = length; Pos = 0; }
        public bool More => Pos < Length;

        private bool Has(int n) => Pos + n <= Length;

        public byte U8() => Has(1) ? Buffer[Pos++] : (byte)0;
        public bool Bool() => U8() != 0;
        public short I16() { if (!Has(2)) { Pos = Length; return 0; } short v = BinaryPrimitives.ReadInt16LittleEndian(Buffer.AsSpan(Pos)); Pos += 2; return v; }
        public int I32() { if (!Has(4)) { Pos = Length; return 0; } int v = BinaryPrimitives.ReadInt32LittleEndian(Buffer.AsSpan(Pos)); Pos += 4; return v; }
        public float F32()
        {
            if (!Has(4)) { Pos = Length; return 0f; }
            float v = BinaryPrimitives.ReadSingleLittleEndian(Buffer.AsSpan(Pos));
            Pos += 4;
            return float.IsFinite(v) ? v : 0f;
        }
        public Vector3 Vec3() => new Vector3(F32(), F32(), F32());
        public float Unit() => U8() / 255f;

        public string Str()
        {
            int n = I16();
            if (n <= 0 || !Has(n)) { if (n > 0) Pos = Length; return ""; }
            string s = Encoding.UTF8.GetString(Buffer, Pos, n);
            Pos += n;
            return s;
        }
    }
}
