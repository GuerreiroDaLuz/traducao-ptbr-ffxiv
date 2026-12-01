using System.Drawing;

namespace TraducaoFFXIV;

public class JanelaPrincipal : Form
{
    static readonly Color Fundo = Color.FromArgb(24, 26, 33), Cartao = Color.FromArgb(34, 37, 46), Texto = Color.FromArgb(232, 234, 240),
        Suave = Color.FromArgb(150, 156, 170), Destaque = Color.FromArgb(214, 170, 82), Verde = Color.FromArgb(110, 196, 130), Vermelho = Color.FromArgb(230, 110, 100);

    readonly TextBox caixaJogo = new();
    readonly Label lSituacao = new(), lVersaoJogo = new(), lTraducao = new();
    readonly Button bInstalar, bRestaurar, bConferir, bPenumbra, bProcurar, bAtualizar;
    Atualizador.Novidade novidade;
    readonly ProgressBar barra = new();
    readonly TextBox registro = new();
    Pacote pacote;
    readonly string arqPacote = Path.Combine(AppContext.BaseDirectory, "traducao.pacote");

    public JanelaPrincipal()
    {
        Text = "Tradução PT-BR de FINAL FANTASY XIV";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        AutoScaleDimensions = new SizeF(96F, 96F); AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Fundo; ForeColor = Texto; Font = new Font("Segoe UI", 10f);
        ClientSize = new Size(820, 690); FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen;

        var titulo = new Label { Text = "Tradução PT-BR", Font = new Font("Segoe UI Semibold", 22f), ForeColor = Destaque, AutoSize = true, Location = new Point(28, 20) };
        var sub = new Label { Text = "FINAL FANTASY XIV em português, direto nos arquivos do jogo, sem Dalamud nem Penumbra.", ForeColor = Suave, AutoSize = false, Location = new Point(31, 64), Size = new Size(764, 24) };
        Controls.AddRange(new Control[] { titulo, sub });
        bAtualizar = Botao("Atualizar", 552, 22, 240, 40, Destaque); bAtualizar.ForeColor = Fundo; bAtualizar.Font = new Font("Segoe UI Semibold", 10f);
        bAtualizar.Visible = false; bAtualizar.Click += (_, _) => Atualizar_Programa();
        Controls.Add(bAtualizar);

        var cJogo = NovoCartao(28, 100, 764, 78);
        cJogo.Controls.Add(new Label { Text = "Pasta do jogo", ForeColor = Suave, AutoSize = true, Location = new Point(16, 10) });
        caixaJogo.SetBounds(16, 36, 620, 28); caixaJogo.BackColor = Fundo; caixaJogo.ForeColor = Texto; caixaJogo.BorderStyle = BorderStyle.FixedSingle;
        caixaJogo.Leave += (_, _) => Atualizar();
        bProcurar = Botao("Procurar...", 648, 34, 100, 32, Cartao);
        bProcurar.Click += (_, _) => EscolherPasta();
        cJogo.Controls.AddRange(new Control[] { caixaJogo, bProcurar });

        var cEstado = NovoCartao(28, 192, 764, 110);
        cEstado.Controls.Add(new Label { Text = "Situação", ForeColor = Suave, AutoSize = true, Location = new Point(16, 10) });
        lSituacao.SetBounds(16, 32, 732, 30); lSituacao.Font = new Font("Segoe UI Semibold", 12f); lSituacao.AutoEllipsis = true;
        lVersaoJogo.SetBounds(16, 68, 360, 22); lVersaoJogo.ForeColor = Suave;
        lTraducao.SetBounds(388, 68, 360, 22); lTraducao.ForeColor = Suave;
        cEstado.Controls.AddRange(new Control[] { lSituacao, lVersaoJogo, lTraducao });

        bInstalar = Botao("Instalar tradução", 28, 318, 244, 48, Destaque); bInstalar.ForeColor = Fundo; bInstalar.Font = new Font("Segoe UI Semibold", 11f);
        bRestaurar = Botao("Restaurar originais", 288, 318, 244, 48, Cartao);
        bConferir = Botao("Conferir", 548, 318, 244, 48, Cartao);
        bPenumbra = new Button();
        var lPenumbra = new LinkLabel { Text = "Prefere usar pelo Penumbra? Gerar pasta de mod...", AutoSize = true, Location = new Point(28, 378), LinkColor = Suave, ActiveLinkColor = Destaque };
        lPenumbra.LinkClicked += (_, _) => GerarPenumbra();
        bInstalar.Click += (_, _) => Executar("Instalando", m => m.Instalar(pacote), true);
        bRestaurar.Click += (_, _) => Executar("Restaurando", m => m.Restaurar(), false);
        bConferir.Click += (_, _) => Executar("Conferindo", m => m.Conferir(), false);
        Controls.AddRange(new Control[] { bInstalar, bRestaurar, bConferir, lPenumbra });

        barra.SetBounds(28, 408, 764, 10); barra.Style = ProgressBarStyle.Continuous;
        registro.SetBounds(28, 428, 764, 170); registro.Multiline = true; registro.ReadOnly = true; registro.ScrollBars = ScrollBars.Vertical;
        registro.BackColor = Cartao; registro.ForeColor = Texto; registro.BorderStyle = BorderStyle.None; registro.Font = new Font("Consolas", 9.5f);
        var aviso = new Label
        {
            Text = "Feche o jogo antes de instalar ou restaurar. Antes de cada manutenção do jogo, use \"Restaurar originais\" e, depois dela, instale de novo. Frases que mudarem no jogo ficam em inglês até a próxima versão da tradução. Modificações do cliente violam os termos da Square Enix: use por sua conta e risco.",
            ForeColor = Suave, AutoSize = false, Location = new Point(28, 610), Size = new Size(764, 66), Font = new Font("Segoe UI", 9f)
        };
        Controls.AddRange(new Control[] { barra, registro, aviso });

        Shown += (_, _) => Iniciar();
    }

    Panel NovoCartao(int x, int y, int w, int h) { var p = new Panel { BackColor = Cartao, Location = new Point(x, y), Size = new Size(w, h) }; Controls.Add(p); return p; }

    Button Botao(string t, int x, int y, int w, int h, Color cor)
    {
        var b = new Button { Text = t, Location = new Point(x, y), Size = new Size(w, h), FlatStyle = FlatStyle.Flat, BackColor = cor, ForeColor = Texto, Cursor = Cursors.Hand };
        b.FlatAppearance.BorderColor = Color.FromArgb(70, 74, 88); b.FlatAppearance.BorderSize = 1;
        return b;
    }

    void Escrever(string s)
    {
        if (InvokeRequired) { BeginInvoke(() => Escrever(s)); return; }
        registro.AppendText(DateTime.Now.ToString("HH:mm:ss  ") + s + Environment.NewLine);
    }

    async void Iniciar()
    {
        var achados = Motor.Procurar();
        caixaJogo.Text = Motor.PastaValida(Properties_Ultima()) ? Properties_Ultima() : achados.FirstOrDefault() ?? "";
        if (achados.Count == 0 && string.IsNullOrEmpty(caixaJogo.Text)) Escrever("Não achei o jogo automaticamente: clique em Procurar e escolha a pasta do FINAL FANTASY XIV.");
        Atualizar();
        if (!File.Exists(arqPacote)) { Escrever("Arquivo da tradução (traducao.pacote) não encontrado ao lado do programa."); return; }
        Escrever("Carregando a tradução...");
        Habilitar(false);
        try
        {
            pacote = await Task.Run(() => Pacote.Carregar(arqPacote));
            lTraducao.Text = $"Tradução: {pacote.Versao}" + (string.IsNullOrEmpty(pacote.Patch) ? "" : $" ({pacote.Patch})");
            Escrever($"Tradução carregada: {pacote.Nome} {pacote.Versao}" + (string.IsNullOrEmpty(pacote.Patch) ? "" : $", feita para o {pacote.Patch}") + $" ({pacote.Textos:N0} textos).");
        }
        catch (Exception ex) { Escrever("Não consegui ler a tradução: " + ex.Message); }
        Habilitar(true);
        ProcurarAtualizacao();
    }

    async void ProcurarAtualizacao()
    {
        try
        {
            novidade = await Atualizador.Procurar();
            if (novidade == null) return;
            bAtualizar.Text = $"Atualizar para {novidade.Versao}";
            bAtualizar.Visible = true;
            Escrever($"Versão nova disponível: {novidade.Titulo}. Clique em \"Atualizar\" (canto superior direito).");
        }
        catch { /* sem internet ou GitHub fora do ar: segue normalmente */ }
    }

    async void Atualizar_Programa()
    {
        if (novidade == null) return;
        var r = MessageBox.Show(this, $"Baixar e instalar a versão {novidade.Versao}?\n\nDepois de atualizar, abra o programa e clique em \"Instalar tradução\" para aplicar a tradução nova.", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (r != DialogResult.Yes) return;
        Habilitar(false); bAtualizar.Enabled = false; barra.Value = 0; barra.Maximum = 100;
        Escrever($"Baixando {novidade.NomeSetup}...");
        try
        {
            var arq = await Atualizador.Baixar(novidade, new Progress<int>(p => barra.Value = Math.Min(100, p)));
            Escrever("Download concluído. Abrindo o instalador...");
            Atualizador.Executar(arq);
            Close();
        }
        catch (Exception ex)
        {
            Escrever("Não consegui baixar a atualização: " + ex.Message + ". Baixe pelo site: " + Atualizador.PaginaReleases);
            Habilitar(true); bAtualizar.Enabled = true;
        }
    }

    static string ArqUltima => Path.Combine(Motor.PastaEstado, "ultima_pasta.txt");
    static string Properties_Ultima() { try { return File.Exists(ArqUltima) ? File.ReadAllText(ArqUltima).Trim() : ""; } catch { return ""; } }

    void EscolherPasta()
    {
        using var d = new FolderBrowserDialog { Description = "Escolha a pasta do FINAL FANTASY XIV (a que contém \"game\" ou a própria pasta \"game\")", UseDescriptionForTitle = true };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        var n = Motor.Normalizar(d.SelectedPath);
        if (n == null) { MessageBox.Show(this, "Essa pasta não parece ser do FINAL FANTASY XIV (não achei game\\sqpack).", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        caixaJogo.Text = n;
        Atualizar();
    }

    void Atualizar()
    {
        var n = Motor.Normalizar(caixaJogo.Text.Trim());
        if (n != null && n != caixaJogo.Text) caixaJogo.Text = n;
        if (n == null) { Pintar("Pasta do jogo não encontrada", Vermelho); lVersaoJogo.Text = ""; return; }
        try { Directory.CreateDirectory(Motor.PastaEstado); File.WriteAllText(ArqUltima, n); } catch { }
        var m = new Motor(n);
        lVersaoJogo.Text = "Versão do jogo: " + m.VersaoJogo;
        switch (m.Situacao())
        {
            case Situacao.Original: Pintar("Original: tradução não instalada", Texto); break;
            case Situacao.Instalado:
                var e = m.Estado();
                int ingles = (int?)e["textos_em_ingles_por_mudanca_do_jogo"] ?? 0;
                Pintar($"Instalada: versão {(string)e["traducao_versao"]} (em {(string)e["quando"]})" + (ingles > 0 ? $" · {ingles:N0} textos em inglês (o jogo mudou)" : ""), ingles > 0 ? Destaque : Verde); break;
            case Situacao.InstaladoAlterado: Pintar("Jogo atualizado com a tradução instalada: use \"Reparar\" no launcher", Vermelho); break;
            case Situacao.Desconhecido: Pintar("Alterados por outro programa: use \"Reparar\" no launcher", Vermelho); break;
            default: Pintar("Pasta do jogo não encontrada", Vermelho); break;
        }
    }

    void Pintar(string t, Color c) { lSituacao.Text = t; lSituacao.ForeColor = c; }

    void Habilitar(bool s) { foreach (var b in new[] { bInstalar, bRestaurar, bConferir, bProcurar }) b.Enabled = s; caixaJogo.Enabled = s; }

    async void Executar(string nome, Action<Motor> acao, bool precisaPacote)
    {
        var n = Motor.Normalizar(caixaJogo.Text.Trim());
        if (n == null) { MessageBox.Show(this, "Escolha a pasta do jogo primeiro.", Text); return; }
        if (precisaPacote && pacote == null) { MessageBox.Show(this, "A tradução não foi carregada.", Text); return; }
        if (Motor.JogoAberto() && nome != "Conferindo") { MessageBox.Show(this, "Feche o jogo antes de continuar.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        Habilitar(false); barra.Value = 0;
        Escrever(nome + "...");
        var m = new Motor(n) { Log = Escrever, Progresso = (a, t) => BeginInvoke(() => { barra.Maximum = t; barra.Value = Math.Min(a, t); }) };
        try { await Task.Run(() => acao(m)); }
        catch (Exception ex) { Escrever("Erro: " + ex.Message); MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
        barra.Value = barra.Maximum;
        Habilitar(true);
        Atualizar();
    }

    async void GerarPenumbra()
    {
        var n = Motor.Normalizar(caixaJogo.Text.Trim());
        if (n == null || pacote == null) { MessageBox.Show(this, "Escolha a pasta do jogo e aguarde a tradução carregar.", Text); return; }
        using var d = new FolderBrowserDialog { Description = "Escolha onde criar a pasta do mod (ex.: a pasta de mods do Penumbra)", UseDescriptionForTitle = true };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        var destino = Path.Combine(d.SelectedPath, "Traducao-PTBR-FFXIV");
        Habilitar(false); barra.Value = 0;
        Escrever("Gerando a pasta do Penumbra em " + destino + "...");
        var m = new Motor(n) { Log = Escrever, Progresso = (a, t) => BeginInvoke(() => { barra.Maximum = t; barra.Value = Math.Min(a, t); }) };
        try { await Task.Run(() => m.GerarPenumbra(pacote, destino)); Escrever("No Penumbra: adicione essa pasta como mod e ative."); }
        catch (Exception ex) { Escrever("Erro: " + ex.Message); }
        Habilitar(true);
    }
}
