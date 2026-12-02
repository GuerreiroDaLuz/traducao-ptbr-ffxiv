<p align="center"><img src="icone.png" width="96" alt="ícone"></p>

# Tradução PT-BR de FINAL FANTASY XIV

FINAL FANTASY XIV em **português do Brasil**: interface, itens, missões, diálogos, ações e status.
O instalador grava a tradução direto nos arquivos do jogo, então ela funciona por qualquer launcher (oficial, Steam ou XIVLauncher)
e **não precisa de Dalamud nem de Penumbra**. Serve inclusive nos dias de manutenção, quando o Dalamud ainda não foi liberado.

<p align="center"><img src="imagens/tela-inicial.jpg" width="760" alt="tela inicial do jogo em português"></p>

## Como fica no jogo

<table>
  <tr>
    <td><img src="imagens/codice-infinito.jpg" alt="O Códice Infinito"></td>
    <td><img src="imagens/diario-de-missoes.jpg" alt="Diário de missões"></td>
  </tr>
  <tr>
    <td align="center">O Códice Infinito: personagens e história</td>
    <td align="center">Diário de missões</td>
  </tr>
  <tr>
    <td><img src="imagens/dever-e-missoes.jpg" alt="Dever e rastreador de missões"></td>
    <td><img src="imagens/menu-personagem.jpg" alt="Menu do personagem"></td>
  </tr>
  <tr>
    <td align="center">Deveres e rastreador de missões</td>
    <td align="center">Menus da interface</td>
  </tr>
</table>

## O instalador

<p align="center"><img src="janela.png" width="640" alt="janela do instalador"></p>

## Download e instalação

1. Baixe o instalador: **[TraducaoFFXIV-Setup.exe](https://github.com/GuerreiroDaLuz/traducao-ptbr-ffxiv/releases/latest/download/TraducaoFFXIV-Setup.exe)**
   (o link é fixo e sempre baixa a versão mais nova; as notas de cada versão ficam em [Releases](../../releases/latest)).
2. Rode o Setup (o Windows pede permissão de administrador, porque o jogo fica em "Arquivos de Programas").
3. Feche o jogo, abra **Tradução PT-BR de FINAL FANTASY XIV** e clique em **Instalar tradução**.
4. Espere a mensagem *Conferência: tudo certo* e abra o jogo.

## Atualizações

- Ao abrir, o programa verifica se há versão nova aqui no GitHub e mostra o botão **Atualizar**: ele baixa e instala a versão nova
  sozinho. Depois é só clicar em **Instalar tradução**.
- As versões seguem o patch do jogo para o qual a tradução foi feita: **7.58.1** = Patch 7.58 hotfix 1. Correções da tradução no mesmo
  patch saem como 7.58.1.1, 7.58.1.2...

## Manutenções do jogo (importante)

- **Antes** de cada manutenção ou atualização: abra o programa e clique em **Restaurar originais**.
- **Depois** da manutenção: clique em **Instalar tradução** de novo.
- Frases que a Square Enix mudar numa atualização ficam em inglês até sair uma versão nova da tradução; o resto continua traduzido.
- Esqueceu de restaurar e o jogo atualizou por cima? Use **Reparar arquivos** no launcher e instale de novo.
- Desinstalar o programa (Configurações > Aplicativos) também restaura os arquivos originais.

## Como funciona

- O pacote de tradução contém **somente o português** e uma impressão digital (hash) de cada frase original. Nenhum arquivo ou texto
  do jogo é distribuído.
- O programa lê os textos do **seu** jogo, aplica o português só onde a frase em inglês é exatamente a que foi traduzida e grava o resultado
  num arquivo novo (`sqpack\ffxiv\0a0000.win32.dat1`), apontando os índices do jogo para ele. O arquivo de dados original não é alterado.
- Uma cópia dos índices originais fica em `%LOCALAPPDATA%\TraducaoFFXIV`; **Restaurar originais** devolve os índices e apaga o arquivo novo.
- Prefere o Penumbra? Com o jogo no estado original, use o link **Gerar pasta de mod** e adicione a pasta no Penumbra.

## Sobre a tradução

- 865 mil textos traduzidos do inglês, com glossário próprio revisado termo a termo para manter a coerência entre missões, itens e interface.
- A partir da 7.58.1: glossário revisado (mais de 50 mil termos) aplicado em todo o jogo, verificação final de coerência e números no formato brasileiro.
- Nomes das expansões ficam em inglês; o jogador é tratado de forma neutra (sem marcar gênero).

## Aviso

Modificações do cliente violam os termos de serviço da Square Enix (o mesmo vale para Dalamud e Penumbra). **Use por sua conta e risco**,
não comente o uso de mods dentro do jogo e evite mostrar a interface traduzida em transmissões públicas.

FINAL FANTASY XIV é marca registrada da Square Enix Holdings Co., Ltd. Este é um projeto de fã, sem relação com a Square Enix.

## Para desenvolvedores

- `app/`: o programa (C#, .NET 8, Windows Forms), usando [Lumina](https://github.com/NotAdam/Lumina) para ler os arquivos do jogo.
- `dados/traducao.pacote`: as traduções (gerado por `gerar_pacote.py`).
- `.github/workflows/publicar.yml`: ao enviar uma tag `v*`, o GitHub compila o programa, gera o Setup e publica a release.
- `setup.iss`: script do [Inno Setup](https://jrsoftware.org/isinfo.php) que gera o instalador.
- Linha de comando: `TraducaoFFXIV.exe --instalar|--restaurar|--conferir [--jogo <pasta game>] [--log <arquivo>]`.
