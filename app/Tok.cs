using System.Text;
using System.Text.RegularExpressions;

// Tokenizador de strings do jogo: texto + marcadores. Macros com ramos de texto (If/Switch...) sao expandidos:
//   @M:<tipo>:<hex abertura>[:0]  abre a macro (02 tipo [tamanho] abertura)
//   @S[:0]                        inicia um ramo de texto (FF [tamanho] conteudo)
//   @P:<hex>                      bytes de expressao entre ramos
//   @E                            fecha a macro (03)
// Os tamanhos sao recalculados na montagem (Build). ":0" indica que o jogo gravou o tamanho (em forma longa)
// sem somar 1 (ha dados do jogo assim). Qualquer falha de analise deixa a macro opaca (hex), como antes.
public static class Tok
{
    public static HashSet<string> Sheets = new();
    static readonly Regex Letras = new("[A-Za-z]", RegexOptions.Compiled);
    static readonly Regex Marc = new(@"\{\d+\}", RegexOptions.Compiled);

    class Info { public int end, j, len, d; public List<(bool str, int s, int n, int d)> itens; }
    static Dictionary<(int, int), Info> cacheMacro = new();
    static Dictionary<(int, int), bool> cacheConteudo = new();

    // le o inteiro bruto: x e o valor gravado; longa = forma F0..FE
    static bool LerBruto(byte[] b, ref int p, int end, out int x, out bool longa)
    {
        x = 0; longa = false;
        if (p >= end) return false;
        int b0 = b[p];
        if (b0 >= 0x01 && b0 <= 0xCF) { x = b0; p++; return true; }
        if (b0 >= 0xF0 && b0 <= 0xFE)
        {
            int mask = (b0 & 0x0F) + 1; p++; int v = 0;
            for (int bit = 3; bit >= 0; bit--) if ((mask & (1 << bit)) != 0) { if (p >= end) return false; v |= b[p++] << (8 * bit); }
            x = v; longa = true; return true;
        }
        return false;
    }

    static IEnumerable<(int len, int d)> Candidatos(int x, bool longa)
    {
        yield return (x - 1, 1);
        if (longa) yield return (x, 0);
    }

    // grava um tamanho: forma curta (len+1 < 0xCF) sempre canonica; forma longa grava len+d
    public static void EscreverTam(List<byte> o, int len, int d)
    {
        int x = len + 1;
        if (x < 0xCF) { o.Add((byte)x); return; }
        x = len + d;
        int flags = 0; var bytes = new List<byte>();
        for (int bit = 3; bit >= 0; bit--)
        {
            byte by = (byte)((x >> (8 * bit)) & 0xFF);
            if (by != 0) { flags |= 1 << bit; bytes.Add(by); }
        }
        o.Add((byte)(0xF0 | (flags - 1)));
        o.AddRange(bytes);
    }

    static bool PularExpr(byte[] b, ref int p, int end, int prof)
    {
        if (p >= end || prof > 20) return false;
        int t = b[p];
        if (t >= 0x01 && t <= 0xCF) { p++; return true; }
        if (t >= 0xD0 && t <= 0xDF) { p++; return true; }
        if (t >= 0xE0 && t <= 0xE7) { p++; return PularExpr(b, ref p, end, prof + 1) && PularExpr(b, ref p, end, prof + 1); }
        if (t >= 0xE8 && t <= 0xEB) { p++; return PularExpr(b, ref p, end, prof + 1); }
        if (t == 0xEC) { p++; return true; }
        if (t >= 0xF0 && t <= 0xFE) return LerBruto(b, ref p, end, out _, out _);
        return false; // 0xFF (string) so e tratado no nivel do payload
    }

    static bool ConteudoValido(byte[] raw, int s, int e, int prof)
    {
        if (prof > 10) return false;
        if (cacheConteudo.TryGetValue((s, e), out var r)) return r;
        bool ok = true;
        for (int i = s; i < e; i++)
        {
            if (raw[i] != 0x02) continue;
            var info = AcharMacro(raw, i, e, prof + 1);
            if (info == null) { ok = false; break; }
            i = info.end;
        }
        cacheConteudo[(s, e)] = ok;
        return ok;
    }

    static bool Payload(byte[] raw, int p, int fim, List<(bool str, int s, int n, int d)> itens, int prof)
    {
        if (p == fim) return true;
        if (raw[p] == 0xFF)
        {
            int q = p + 1;
            if (!LerBruto(raw, ref q, fim, out int x, out bool longa)) return false;
            foreach (var (len, d) in Candidatos(x, longa))
            {
                if (len < 0 || q + len > fim) continue;
                if (!ConteudoValido(raw, q, q + len, prof)) continue;
                itens.Add((true, q, len, d));
                if (Payload(raw, q + len, fim, itens, prof)) return true;
                itens.RemoveAt(itens.Count - 1);
            }
            return false;
        }
        int np = p;
        if (!PularExpr(raw, ref np, fim, 0)) return false;
        itens.Add((false, p, np - p, 1));
        if (Payload(raw, np, fim, itens, prof)) return true;
        itens.RemoveAt(itens.Count - 1);
        return false;
    }

    static Info AcharMacro(byte[] raw, int i, int e, int prof)
    {
        if (cacheMacro.TryGetValue((i, e), out var c)) return c;
        Info res = null;
        int j = i + 2;
        if (j < e && prof <= 10)
        {
            int p = j;
            if (LerBruto(raw, ref p, e, out int x, out bool longa))
            {
                foreach (var (len, d) in Candidatos(x, longa))
                {
                    int end = p + len;
                    if (len < 0 || end >= e || raw[end] != 0x03) continue;
                    var itens = new List<(bool str, int s, int n, int d)>();
                    if (!Payload(raw, p, end, itens, prof)) continue;
                    res = new Info { end = end, j = p, len = len, d = d, itens = itens };
                    break;
                }
            }
        }
        cacheMacro[(i, e)] = res;
        return res;
    }

    static bool Expandir(byte[] raw, int i, Info info, StringBuilder sb, List<string> tags)
    {
        int tipo = raw[i + 1];
        // junta expressoes opacas consecutivas
        var itens = new List<(bool str, int s, int n, int d)>();
        foreach (var it in info.itens)
        {
            if (!it.str && itens.Count > 0 && !itens[^1].str && itens[^1].s + itens[^1].n == it.s) itens[^1] = (false, itens[^1].s, itens[^1].n + it.n, 1);
            else itens.Add(it);
        }
        if (!itens.Any(x => x.str)) return false;
        bool util = false;
        foreach (var it in itens.Where(x => x.str))
        {
            var sb2 = new StringBuilder(); var t2 = new List<string>();
            TokenizarInterno(raw, it.s, it.s + it.n, sb2, t2);
            var plano = Marc.Replace(sb2.ToString(), "").Trim();
            if (Letras.IsMatch(plano) && !Sheets.Contains(plano)) { util = true; break; }
        }
        if (!util) return false;
        int k = 0; var p0 = Array.Empty<byte>();
        if (!itens[0].str) { p0 = raw[itens[0].s..(itens[0].s + itens[0].n)]; k = 1; }
        tags.Add("@M:" + tipo.ToString("X2") + ":" + Convert.ToHexString(p0) + (info.d == 0 ? ":0" : "")); sb.Append('{').Append(tags.Count - 1).Append('}');
        for (; k < itens.Count; k++)
        {
            var it = itens[k];
            if (it.str)
            {
                tags.Add(it.d == 0 ? "@S:0" : "@S"); sb.Append('{').Append(tags.Count - 1).Append('}');
                TokenizarInterno(raw, it.s, it.s + it.n, sb, tags);
            }
            else { tags.Add("@P:" + Convert.ToHexString(raw, it.s, it.n)); sb.Append('{').Append(tags.Count - 1).Append('}'); }
        }
        tags.Add("@E"); sb.Append('{').Append(tags.Count - 1).Append('}');
        return true;
    }

    // ponto de entrada: limpa os caches e tokeniza
    public static void Tokenizar(byte[] raw, int s, int e, StringBuilder sb, List<string> tags)
    {
        cacheMacro.Clear(); cacheConteudo.Clear();
        TokenizarInterno(raw, s, e, sb, tags);
    }

    static int FimAntigo(byte[] raw, int i, int e)
    {
        // comportamento original: tamanho x-1 e, se nao fechar com 03, primeiro 03 depois do inicio
        int j = i + 2;
        if (j >= e) return -1;
        int p = j;
        if (!LerBruto(raw, ref p, e, out int x, out _)) return -1;
        int end = p + x - 1;
        if (end >= e || end < 0 || raw[end] != 0x03)
        {
            end = Array.IndexOf(raw, (byte)0x03, i, e - i);
            if (end < 0) end = e - 1;
        }
        return end;
    }

    static void TokenizarInterno(byte[] raw, int s, int e, StringBuilder sb, List<string> tags)
    {
        var strict = new UTF8Encoding(false, true);
        for (int i = s; i < e; i++)
        {
            if (raw[i] == 0x02)
            {
                var info = AcharMacro(raw, i, e, 0);
                int ntag = tags.Count; int nsb = sb.Length;
                if (info != null && Expandir(raw, i, info, sb, tags)) { i = info.end; continue; }
                tags.RemoveRange(ntag, tags.Count - ntag); sb.Length = nsb;
                int end = info != null ? info.end : FimAntigo(raw, i, e);
                if (end < 0) { tags.Add(Convert.ToHexString(raw, i, e - i)); sb.Append('{').Append(tags.Count - 1).Append('}'); break; }
                tags.Add(Convert.ToHexString(raw, i, end - i + 1));
                sb.Append('{').Append(tags.Count - 1).Append('}');
                i = end;
            }
            else
            {
                int ss = i; while (i + 1 < e && raw[i + 1] != 0x02) i++;
                int p = ss, fimSeg = i + 1;
                while (p < fimSeg)
                {
                    int need = 0; byte c = raw[p];
                    if (c < 0x80) need = 1; else if (c >= 0xC2 && c < 0xE0) need = 2; else if (c >= 0xE0 && c < 0xF0) need = 3; else if (c >= 0xF0 && c < 0xF5) need = 4;
                    bool ok = false;
                    if (need > 0 && p + need <= fimSeg) { try { strict.GetString(raw, p, need); ok = true; } catch { } }
                    if (ok) { sb.Append(Encoding.UTF8.GetString(raw, p, need)); p += need; }
                    else { tags.Add(Convert.ToHexString(raw, p, 1)); sb.Append('{').Append(tags.Count - 1).Append('}'); p += 1; }
                }
            }
        }
    }
}
