using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace MusicianTax.Features;

/// <summary>Minimal reader and writer of NumPy <c>.npy</c> files (version 1.0, little endian, C order).</summary>
public static class Npy
{
    public static byte[] Write(float[] data, params int[] shape) =>
        Encode("<f4", shape, data.Length * 4, span =>
        {
            for (var i = 0; i < data.Length; i++)
            {
                BinaryPrimitives.WriteSingleLittleEndian(span[(4 * i)..], data[i]);
            }
        });

    public static byte[] Write(int[] data) => Encode("<i4", [data.Length], data.Length * 4, span =>
        {
            for (var i = 0; i < data.Length; i++)
            {
                BinaryPrimitives.WriteInt32LittleEndian(span[(4 * i)..], data[i]);
            }
        });

    public static byte[] Write(long[] data) => Encode("<i8", [data.Length], data.Length * 8, span =>
        {
            for (var i = 0; i < data.Length; i++)
            {
                BinaryPrimitives.WriteInt64LittleEndian(span[(8 * i)..], data[i]);
            }
        });

    /// <summary>Read a float32 (or float64, converted) array and its shape.</summary>
    public static (float[] Data, int[] Shape) ReadFloat(string path) =>
        ReadFloat(File.ReadAllBytes(path));

    public static (float[] Data, int[] Shape) ReadFloat(byte[] bytes)
    {
        var (descr, shape, offset) = Header(bytes);
        var count = shape.Aggregate(1, (a, b) => a * b);
        var data = new float[count];
        var body = bytes.AsSpan(offset);
        switch (descr)
        {
            case "<f4":
                for (var i = 0; i < count; i++)
                {
                    data[i] = BinaryPrimitives.ReadSingleLittleEndian(body[(4 * i)..]);
                }

                break;
            case "<f8":
                for (var i = 0; i < count; i++)
                {
                    data[i] = (float)BinaryPrimitives.ReadDoubleLittleEndian(body[(8 * i)..]);
                }

                break;
            default:
                throw new InvalidDataException($"Unsupported .npy dtype {descr}.");
        }

        return (data, shape);
    }

    /// <summary>Read a 1-D int32 array.</summary>
    public static int[] ReadInt32(byte[] bytes)
    {
        var (descr, shape, offset) = Header(bytes);
        if (descr != "<i4" || shape.Length != 1)
        {
            throw new InvalidDataException($"Expected a 1-D <i4 array, got {descr}.");
        }

        var data = new int[shape[0]];
        for (var i = 0; i < data.Length; i++)
        {
            data[i] = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset + (4 * i)));
        }

        return data;
    }

    /// <summary>Read a 1-D int64 array.</summary>
    public static long[] ReadInt64(byte[] bytes)
    {
        var (descr, shape, offset) = Header(bytes);
        if (descr != "<i8" || shape.Length != 1)
        {
            throw new InvalidDataException($"Expected a 1-D <i8 array, got {descr}.");
        }

        var data = new long[shape[0]];
        for (var i = 0; i < data.Length; i++)
        {
            data[i] = BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan(offset + (8 * i)));
        }

        return data;
    }

    private static (string Descr, int[] Shape, int Offset) Header(byte[] bytes)
    {
        if (
            bytes.Length < 10
            || bytes[0] != 0x93
            || Encoding.ASCII.GetString(bytes, 1, 5) != "NUMPY"
        )
        {
            throw new InvalidDataException("Not an .npy file.");
        }

        int len,
            start;
        if (bytes[6] == 1)
        {
            len = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(8));
            start = 10;
        }
        else
        {
            len = (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8));
            start = 12;
        }

        var header = Encoding.ASCII.GetString(bytes, start, len);
        if (header.Contains("'fortran_order': True", StringComparison.Ordinal))
        {
            throw new InvalidDataException("Fortran order is not supported.");
        }

        var descr = Between(header, "'descr': '", "'");
        var shapeText = Between(header, "'shape': (", ")");
        var shape = shapeText
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => int.Parse(s, CultureInfo.InvariantCulture))
            .ToArray();
        return (descr, shape, start + len);
    }

    private static string Between(string s, string a, string b)
    {
        var i = s.IndexOf(a, StringComparison.Ordinal) + a.Length;
        return s[i..s.IndexOf(b, i, StringComparison.Ordinal)];
    }

    private delegate void Filler(Span<byte> body);

    private static byte[] Encode(string descr, int[] shape, int bodyLength, Filler fill)
    {
        var shapeText =
            shape.Length == 1
                ? shape[0].ToString(CultureInfo.InvariantCulture) + ","
                : string.Join(", ", shape.Select(s => s.ToString(CultureInfo.InvariantCulture)));
        var dict = $"{{'descr': '{descr}', 'fortran_order': False, 'shape': ({shapeText}), }}";
        var total = 10 + dict.Length + 1;
        var pad = (64 - (total % 64)) % 64;
        var header = dict + new string(' ', pad) + "\n";
        var bytes = new byte[10 + header.Length + bodyLength];
        bytes[0] = 0x93;
        Encoding.ASCII.GetBytes("NUMPY", bytes.AsSpan(1));
        bytes[6] = 1;
        bytes[7] = 0;
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(8), (ushort)header.Length);
        Encoding.ASCII.GetBytes(header, bytes.AsSpan(10));
        fill(bytes.AsSpan(10 + header.Length));
        return bytes;
    }
}
