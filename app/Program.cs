namespace TraducaoFFXIV;

static class Program
{
    // Sem argumentos: abre a janela. Linha de comando (testes e desinstalador):
    //   TraducaoFFXIV.exe --instalar|--restaurar|--conferir [--jogo <pasta game>] [--pacote <arquivo>] [--log <arquivo>] [--sem-checar-jogo]
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new JanelaPrincipal());
            return 0;
        }
        if (args[0] == "--captura")  // imagem da janela (para o README)
        {
            ApplicationConfiguration.Initialize();
            var j = new JanelaPrincipal();
            var t = new System.Windows.Forms.Timer { Interval = 6000 };
            t.Tick += (_, _) => { t.Stop(); using var bmp = new Bitmap(j.Width, j.Height); j.DrawToBitmap(bmp, new Rectangle(0, 0, j.Width, j.Height)); bmp.Save(args[1]); j.Close(); };
            j.Shown += (_, _) => t.Start();
            Application.Run(j);
            return 0;
        }
        if (args[0] == "--testar-atualizacao")  // teste: procura e baixa (não executa) a versão nova
        {
            var n = Atualizador.Procurar().GetAwaiter().GetResult();
            File.WriteAllText(args[1], n == null ? "sem versão nova" : $"{n.Versao} {n.UrlSetup} -> " + Atualizador.Baixar(n, null).GetAwaiter().GetResult());
            return 0;
        }
        string Arg(string nome) { int i = Array.IndexOf(args, nome); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        var logArq = Arg("--log");
        void Log(string s) { if (logArq != null) File.AppendAllText(logArq, DateTime.Now.ToString("HH:mm:ss  ") + s + Environment.NewLine); }
        try
        {
            string registrado = null;
            try { registrado = (string)new Motor("").Estado()["jogo"]; } catch { }
            var jogo = Motor.Normalizar(Arg("--jogo")) ?? Motor.Normalizar(registrado) ?? Motor.Procurar().FirstOrDefault();
            if (jogo == null) { Log("jogo não encontrado"); return 2; }
            var m = new Motor(jogo) { Log = Log };
            bool checar = !args.Contains("--sem-checar-jogo");
            Log("jogo: " + jogo + " | versão " + m.VersaoJogo + " | situação " + m.Situacao());
            if (args.Contains("--instalar"))
                m.Instalar(Pacote.Carregar(Arg("--pacote") ?? Path.Combine(AppContext.BaseDirectory, "traducao.pacote")), checar);
            else if (args.Contains("--restaurar"))
            {
                if (args.Contains("--se-instalado") && m.Situacao() != Situacao.Instalado) { Log("nada a restaurar"); return 0; }
                m.Restaurar(checar);
            }
            else if (args.Contains("--conferir")) return m.Conferir() ? 0 : 1;
            Log("situação final: " + m.Situacao());
            return 0;
        }
        catch (Exception ex) { Log("ERRO: " + ex); return 1; }
    }
}
