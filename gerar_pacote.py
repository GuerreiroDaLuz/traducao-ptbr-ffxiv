"""Gera o pacote de distribuição (traducao.pacote): só as traduções e a impressão digital do inglês de cada texto
(SHA-256 do inglês + marcadores, 8 bytes). Nenhum texto ou arquivo original do jogo vai no pacote.
Uso: python -I gerar_pacote.py <pasta_en> <pasta_pt> <saida> <nome> <versao> ["Patch 7.58 hotfix 1"]
Versão = patch do jogo em números (7.58 hotfix 1 -> 7.58.1); correções da tradução no mesmo patch: 7.58.1.1, 7.58.1.2..."""
import gzip, hashlib, json, sys
from pathlib import Path

EN, PT, SAIDA, NOME, VERSAO = Path(sys.argv[1]), Path(sys.argv[2]), Path(sys.argv[3]), sys.argv[4], sys.argv[5]
PATCH = sys.argv[6] if len(sys.argv) > 6 else ""


def digital(en, tags):
    return hashlib.sha256((en + "\0" + "\u0001".join(tags or [])).encode("utf-8")).hexdigest()[:16]


# colunas técnicas (o jogo usa o valor como dado): ficam sempre com o original do jogo. Completion col 2 traduzida trava o jogo.
PROTEGIDAS = {"Completion": {2}}
planilhas, total, sem_en = {}, 0, 0
for pp in sorted(PT.glob("*.json")):
    pe = EN / pp.name
    if not pe.exists():
        continue
    en = {(e["row"], e["col"]): e for e in json.loads(pe.read_text(encoding="utf-8-sig"))}
    linhas = []
    for r in json.loads(pp.read_text(encoding="utf-8-sig")):
        e = en.get((r["row"], r["col"]))
        if r["col"] in PROTEGIDAS.get(pp.stem.replace("__", "/"), ()):
            continue
        if not e:
            sem_en += 1
            continue
        linhas.append([r["row"], r["col"], digital(e["en"], e.get("tags")), r["pt"]])
    if linhas:
        planilhas[pp.stem.replace("__", "/")] = linhas
        total += len(linhas)
doc = {"formato": 1, "nome": NOME, "versao": VERSAO, "patch": PATCH,
       "descricao": "Tradução de FINAL FANTASY XIV para o português do Brasil (%s %s%s)." % (NOME, VERSAO, ", " + PATCH if PATCH else ""), "planilhas": planilhas}
with gzip.open(SAIDA, "wt", encoding="utf-8", compresslevel=9) as f:
    json.dump(doc, f, ensure_ascii=False, separators=(",", ":"))
print("planilhas: %d | textos: %d | sem inglês correspondente (ignorados): %d | arquivo: %.1f MB" % (len(planilhas), total, sem_en, SAIDA.stat().st_size / 1e6))
