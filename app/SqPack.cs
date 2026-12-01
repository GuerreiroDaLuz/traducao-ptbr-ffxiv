using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace TraducaoFFXIV;

// Formato SqPack (o mesmo conferido nos arquivos do jogo e testado no instalador em Python):
// índice .index = entradas de 16 bytes (hash pasta<<32 | hash arquivo, dado); .index2 = 8 bytes (hash do caminho, dado);
// dado = (offset/8) | (dat << 1); contador de dats em 0x450; SHA1 do segmento em 0x410 e do cabeçalho em 0x7C0.
public static class SqPack
{
    public const int Bloco = 16000;
    public static readonly byte[] Marca = Encoding.ASCII.GetBytes("PTBR-TRADUCAO-DEF");

    public static uint Crc(string s)
    {
        var b = Encoding.UTF8.GetBytes(s.ToLowerInvariant());
        uint c = 0xFFFFFFFF;
        foreach (var x in b)
        {
            c ^= x;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? (c >> 1) ^ 0xEDB88320u : c >> 1;
        }
        return c; // crc32 sem a inversão final = crc32(zlib) ^ 0xFFFFFFFF
    }

    public static byte[] ComprimirPadrao(byte[] raw)
    {
        var blocos = new List<(byte[] corpo, int u)>();
        for (int i = 0; i < raw.Length; i += Bloco)
        {
            int n = Math.Min(Bloco, raw.Length - i);
            byte[] comp;
            using (var ms = new MemoryStream())
            {
                using (var ds = new DeflateStream(ms, CompressionLevel.SmallestSize, true)) ds.Write(raw, i, n);
                comp = ms.ToArray();
            }
            int tam = 16 + comp.Length;
            int pad = (128 - tam % 128) % 128;
            var corpo = new byte[tam + pad];
            BinaryPrimitives.WriteUInt32LittleEndian(corpo.AsSpan(0), 16);
            BinaryPrimitives.WriteUInt32LittleEndian(corpo.AsSpan(4), 0);
            BinaryPrimitives.WriteUInt32LittleEndian(corpo.AsSpan(8), (uint)comp.Length);
            BinaryPrimitives.WriteUInt32LittleEndian(corpo.AsSpan(12), (uint)n);
            comp.CopyTo(corpo, 16);
            blocos.Add((corpo, n));
        }
        int cab = 24 + 8 * blocos.Count;
        cab += (128 - cab % 128) % 128;
        int total = blocos.Sum(b => b.corpo.Length);
        var saida = new byte[cab + total];
        var s = saida.AsSpan();
        BinaryPrimitives.WriteUInt32LittleEndian(s[0..], (uint)cab);
        BinaryPrimitives.WriteUInt32LittleEndian(s[4..], 2);
        BinaryPrimitives.WriteUInt32LittleEndian(s[8..], (uint)raw.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(s[12..], (uint)(total / 128));
        BinaryPrimitives.WriteUInt32LittleEndian(s[16..], (uint)(total / 128));
        BinaryPrimitives.WriteUInt32LittleEndian(s[20..], (uint)blocos.Count);
        int pos = 0, o = cab;
        for (int i = 0; i < blocos.Count; i++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(s[(24 + 8 * i)..], (uint)pos);
            BinaryPrimitives.WriteUInt16LittleEndian(s[(28 + 8 * i)..], (ushort)blocos[i].corpo.Length);
            BinaryPrimitives.WriteUInt16LittleEndian(s[(30 + 8 * i)..], (ushort)blocos[i].u);
            blocos[i].corpo.CopyTo(saida, o);
            pos += blocos[i].corpo.Length;
            o += blocos[i].corpo.Length;
        }
        return saida;
    }

    public static byte[] LerPadrao(Stream f, long off)
    {
        var cab = new byte[24];
        f.Position = off; f.ReadExactly(cab);
        uint hs = BinaryPrimitives.ReadUInt32LittleEndian(cab), tipo = BinaryPrimitives.ReadUInt32LittleEndian(cab.AsSpan(4));
        uint raw = BinaryPrimitives.ReadUInt32LittleEndian(cab.AsSpan(8)), n = BinaryPrimitives.ReadUInt32LittleEndian(cab.AsSpan(20));
        if (tipo != 2) throw new InvalidDataException("tipo " + tipo);
        var tab = new byte[8 * n]; f.ReadExactly(tab);
        var outp = new MemoryStream();
        for (int i = 0; i < n; i++)
        {
            uint bo = BinaryPrimitives.ReadUInt32LittleEndian(tab.AsSpan(8 * i));
            var bh = new byte[16];
            f.Position = off + hs + bo; f.ReadExactly(bh);
            int cs = (int)BinaryPrimitives.ReadUInt32LittleEndian(bh.AsSpan(8)), us = (int)BinaryPrimitives.ReadUInt32LittleEndian(bh.AsSpan(12));
            var dados = new byte[cs == 32000 ? us : cs]; f.ReadExactly(dados);
            if (cs == 32000) outp.Write(dados);
            else using (var ds = new DeflateStream(new MemoryStream(dados), CompressionMode.Decompress)) ds.CopyTo(outp);
        }
        if (outp.Length != raw) throw new InvalidDataException("tamanho");
        return outp.ToArray();
    }
}

public class Indice
{
    public readonly string Caminho;
    public readonly int Tipo;
    public readonly byte[] B;
    readonly int segOff, segTam;
    readonly Dictionary<ulong, int> pos = new();

    public Indice(string caminho, int tipo)
    {
        Caminho = caminho; Tipo = tipo;
        B = File.ReadAllBytes(caminho);
        segOff = (int)BinaryPrimitives.ReadUInt32LittleEndian(B.AsSpan(0x408));
        segTam = (int)BinaryPrimitives.ReadUInt32LittleEndian(B.AsSpan(0x40C));
        int passo = tipo == 1 ? 16 : 8;
        for (int i = 0; i < segTam / passo; i++)
        {
            int o = segOff + i * passo;
            ulong h = tipo == 1 ? BinaryPrimitives.ReadUInt64LittleEndian(B.AsSpan(o)) : BinaryPrimitives.ReadUInt32LittleEndian(B.AsSpan(o));
            pos[h] = o + (tipo == 1 ? 8 : 4);
        }
    }

    ulong Chave(string caminho)
    {
        int k = caminho.LastIndexOf('/');
        return Tipo == 1 ? ((ulong)SqPack.Crc(caminho[..k]) << 32) | SqPack.Crc(caminho[(k + 1)..]) : SqPack.Crc(caminho);
    }

    public uint? Dado(string caminho) => pos.TryGetValue(Chave(caminho), out var o) ? BinaryPrimitives.ReadUInt32LittleEndian(B.AsSpan(o)) : null;
    public void Apontar(string caminho, int dat, long off) => BinaryPrimitives.WriteUInt32LittleEndian(B.AsSpan(pos[Chave(caminho)]), (uint)(off / 8) | (uint)(dat << 1));
    public uint Dats => BinaryPrimitives.ReadUInt32LittleEndian(B.AsSpan(0x450));

    public byte[] Fechar(int dats)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(B.AsSpan(0x450), (uint)dats);
        SHA1.HashData(B.AsSpan(segOff, segTam)).CopyTo(B, 0x410);
        SHA1.HashData(B.AsSpan(0x400, 960)).CopyTo(B, 0x7C0);
        return B;
    }

    public static (int dat, long off) Local(uint d) => ((int)((d & 0xE) >> 1), (long)(d & ~0xFu) * 8);
}
