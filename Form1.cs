using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Xml.Linq;

namespace XmlViewer
{
    public partial class Form1 : Form
    {
        private static class Dracula
        {
            public static readonly Color Background  = ColorTranslator.FromHtml("#282a36");
            public static readonly Color CurrentLine = ColorTranslator.FromHtml("#44475a");
            public static readonly Color Foreground  = ColorTranslator.FromHtml("#f8f8f2");
            public static readonly Color Comment     = ColorTranslator.FromHtml("#6272a4");
            public static readonly Color Cyan        = ColorTranslator.FromHtml("#8be9fd");
            public static readonly Color Green       = ColorTranslator.FromHtml("#50fa7b");
            public static readonly Color Orange      = ColorTranslator.FromHtml("#ffb86c");
            public static readonly Color Pink        = ColorTranslator.FromHtml("#ff79c6");
            public static readonly Color Purple      = ColorTranslator.FromHtml("#bd93f9");
            public static readonly Color Yellow      = ColorTranslator.FromHtml("#f1fa8c");
        }

        private const string RtfColorTable =
            @"{\colortbl;" +
            @"\red248\green248\blue242;" + // cf1 Foreground
            @"\red139\green233\blue253;" + // cf2 Cyan
            @"\red255\green121\blue198;" + // cf3 Pink
            @"\red80\green250\blue123;" +   // cf4 Green
            @"\red255\green184\blue108;" +  // cf5 Orange
            @"\red189\green147\blue249;" +  // cf6 Purple
            @"}";

        private static readonly Regex RegexJsonTokens = new Regex(
            @"(?<chave>""(?:\\.|[^""\\])*"")(?=\s*:)|" +
            @"(?<sep>:)|" +
            @"(?<valorStr>(?<=:\s*)""(?:\\.|[^""\\])*"")|" +
            @"(?<num>(?<=:\s*)-?\d+(?:\.\d+)?(?:[eE][+-]?\d+)?)|" +
            @"(?<boolNull>(?<=:\s*)\b(?:true|false|null)\b)",
            RegexOptions.Compiled);

        private static readonly Regex RegexXmlTags = new Regex(
            @"<\/?[\w:.-]+",
            RegexOptions.Compiled);

        private static readonly Regex RegexXmlValores = new Regex(
            @">([^<]+)<",
            RegexOptions.Compiled);

        private RichTextBox rtbEntrada = null!;
        private TabControl tabResultado = null!;
        private Button btnProcessar = null!;
        private Button btnLimpar = null!;
        private Label lblStatus = null!;
        private System.Windows.Forms.Timer timerFormatacao = null!;
        private bool processandoTexto = false;

        private int ultimoDestaqueIndex = -1;
        private int ultimoDestaqueLength = 0;
        private Color ultimoDestaqueCorOriginal = Color.Empty;
        private Color ultimoDestaqueFundoOriginal = Color.Empty;

        public Form1()
        {
            InitializeComponent();
            MontarTela();
            AplicarTemaDracula();

            timerFormatacao = new System.Windows.Forms.Timer { Interval = 250 };
            timerFormatacao.Tick += TimerFormatacao_Tick;
        }

        private void MontarTela()
        {
            this.Text = "Visualizador de XML e JSON - Jhonatan Cavalcante";
            this.Width = 1250;
            this.Height = 760;
            this.StartPosition = FormStartPosition.CenterScreen;

            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                SplitterDistance = 480,
                Orientation = Orientation.Vertical,
                BackColor = Dracula.Background
            };

            var lblEntrada = new Label
            {
                Text = "Cole o XML ou JSON de retorno aqui:",
                Dock = DockStyle.Top,
                Height = 25,
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = Dracula.Pink,
                BackColor = Dracula.Background
            };

            rtbEntrada = new RichTextBox
            {
                Multiline = true,
                ScrollBars = RichTextBoxScrollBars.Both,
                Dock = DockStyle.Fill,
                Font = new Font("Consolas", 10),
                WordWrap = false,
                BackColor = Dracula.CurrentLine,
                ForeColor = Dracula.Foreground,
                BorderStyle = BorderStyle.FixedSingle,
                DetectUrls = false,
                HideSelection = false
            };
            rtbEntrada.TextChanged += TxtEntrada_TextChanged;

            lblStatus = new Label
            {
                Text = "Aguardando dados...",
                Dock = DockStyle.Bottom,
                Height = 22,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 8, FontStyle.Italic),
                ForeColor = Dracula.Comment,
                BackColor = Dracula.Background
            };

            var panelBotoes = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 45,
                FlowDirection = FlowDirection.LeftToRight,
                Padding = new Padding(0, 6, 0, 0),
                BackColor = Dracula.Background
            };

            btnProcessar = new Button
            {
                Text = "▶ Processar Dados",
                Width = 150,
                Height = 32,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                BackColor = Dracula.Purple,
                ForeColor = Dracula.Background,
                Cursor = Cursors.Hand
            };
            btnProcessar.FlatAppearance.BorderSize = 0;

            btnLimpar = new Button
            {
                Text = "Limpar",
                Width = 90,
                Height = 32,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                BackColor = Dracula.Comment,
                ForeColor = Dracula.Foreground,
                Cursor = Cursors.Hand
            };
            btnLimpar.FlatAppearance.BorderSize = 0;

            btnProcessar.Click += BtnProcessar_Click;
            btnLimpar.Click += (s, e) =>
            {
                timerFormatacao.Stop();
                rtbEntrada.Clear();
                tabResultado.TabPages.Clear();
                lblStatus.Text = "Aguardando dados...";
                lblStatus.ForeColor = Dracula.Comment;
                ultimoDestaqueIndex = -1;
            };

            panelBotoes.Controls.Add(btnProcessar);
            panelBotoes.Controls.Add(btnLimpar);

            split.Panel1.Controls.Add(rtbEntrada);
            split.Panel1.Controls.Add(lblEntrada);
            split.Panel1.Controls.Add(lblStatus);
            split.Panel1.Controls.Add(panelBotoes);
            split.Panel1.BackColor = Dracula.Background;

            var lblResultado = new Label
            {
                Text = "Dados em formato de tabela (Dê duplo-clique numa célula para achar no texto):",
                Dock = DockStyle.Top,
                Height = 25,
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = Dracula.Pink,
                BackColor = Dracula.Background
            };

            tabResultado = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9),
                BackColor = Dracula.Background,
                ForeColor = Dracula.Foreground
            };

            split.Panel2.Controls.Add(tabResultado);
            split.Panel2.Controls.Add(lblResultado);
            split.Panel2.BackColor = Dracula.Background;

            this.Controls.Add(split);
            this.BackColor = Dracula.Background;
        }

        private void TxtEntrada_TextChanged(object? sender, EventArgs e)
        {
            if (processandoTexto) return;

            if (string.IsNullOrEmpty(rtbEntrada.Text))
            {
                timerFormatacao.Stop();
                lblStatus.Text = "Aguardando dados...";
                lblStatus.ForeColor = Dracula.Comment;
                return;
            }

            timerFormatacao.Stop();
            timerFormatacao.Start();
        }

        private void TimerFormatacao_Tick(object? sender, EventArgs e)
        {
            timerFormatacao.Stop();
            if (processandoTexto || IsDisposed) return;

            string texto = rtbEntrada.Text ?? "";
            string textoTrim = texto.Trim();
            if (textoTrim.Length == 0) return;

            bool temEntidades = texto.Contains("&lt;") || texto.Contains("&gt;") ||
                                texto.Contains("&quot;") || texto.Contains("&apos;");

            if (temEntidades)
            {
                try
                {
                    processandoTexto = true;
                    int caretPos = rtbEntrada.SelectionStart;
                    string normalizado = NormalizarXml(texto);
                    rtbEntrada.Text = normalizado;
                    rtbEntrada.SelectionStart = Math.Max(0, Math.Min(caretPos, normalizado.Length));
                    texto = rtbEntrada.Text;
                    textoTrim = texto.Trim();
                }
                finally
                {
                    processandoTexto = false;
                }
            }

            if (textoTrim.StartsWith("{") || textoTrim.StartsWith("["))
            {
                try
                {
                    processandoTexto = true;
                    var options = new JsonDocumentOptions
                    {
                        AllowTrailingCommas = true,
                        CommentHandling = JsonCommentHandling.Skip
                    };
                    using var doc = JsonDocument.Parse(textoTrim, options);

                    string formatado = JsonSerializer.Serialize(
                        doc.RootElement,
                        new JsonSerializerOptions { WriteIndented = true });

                    if (texto != formatado)
                    {
                        texto = formatado;
                    }

                    lblStatus.Text = "✔ JSON Identado";
                    lblStatus.ForeColor = Dracula.Green;

                    AplicarCores(texto, isJson: true);
                }
                catch (JsonException)
                {
                    AplicarCores(texto, isJson: true);
                }
                finally
                {
                    processandoTexto = false;
                }
            }
            else if (textoTrim.StartsWith("<"))
            {
                lblStatus.Text = "✔ XML Normalizado";
                lblStatus.ForeColor = Dracula.Green;
                AplicarCores(texto, isJson: false);
            }
        }

        private void AplicarCores(string texto, bool isJson)
        {
            if (string.IsNullOrEmpty(texto)) return;

            if (texto.Length > 300_000)
            {
                lblStatus.Text = "ℹ Texto grande: coloração automática ignorada para manter a fluidez.";
                lblStatus.ForeColor = Dracula.Cyan;
                return;
            }

            processandoTexto = true;
            try
            {
                int caretPos = rtbEntrada.SelectionStart;
                ultimoDestaqueIndex = -1;

                int[] coresPorChar = new int[texto.Length];
                for (int i = 0; i < coresPorChar.Length; i++)
                    coresPorChar[i] = 1;

                if (isJson)
                {
                    foreach (Match m in RegexJsonTokens.Matches(texto))
                    {
                        if (m.Groups["chave"].Success)
                            PreencherCor(coresPorChar, m.Groups["chave"], 2);
                        else if (m.Groups["sep"].Success)
                            PreencherCor(coresPorChar, m.Groups["sep"], 3);
                        else if (m.Groups["valorStr"].Success)
                            PreencherCor(coresPorChar, m.Groups["valorStr"], 4);
                        else if (m.Groups["num"].Success)
                            PreencherCor(coresPorChar, m.Groups["num"], 5);
                        else if (m.Groups["boolNull"].Success)
                            PreencherCor(coresPorChar, m.Groups["boolNull"], 6);
                    }
                }
                else
                {
                    foreach (Match m in RegexXmlTags.Matches(texto))
                        PreencherCor(coresPorChar, m, 3);

                    foreach (Match m in RegexXmlValores.Matches(texto))
                        PreencherCor(coresPorChar, m.Groups[1], 4);
                }

                string rtf = ConstruirRtf(texto, coresPorChar);
                rtbEntrada.Rtf = rtf;
                rtbEntrada.SelectionStart = Math.Max(0, Math.Min(caretPos, rtbEntrada.TextLength));
            }
            finally
            {
                processandoTexto = false;
            }
        }

        private static string ConstruirRtf(string texto, int[] coresPorChar)
        {
            var sb = new StringBuilder(texto.Length + 256);
            sb.Append(@"{\rtf1\ansi\deff0");
            sb.Append(RtfColorTable);
            sb.Append(@"{\fonttbl{\f0\fmodern Consolas;}}");
            sb.Append(@"\f0\fs20 ");

            int corAtual = -1;

            for (int i = 0; i < texto.Length; i++)
            {
                int corChar = coresPorChar[i];
                if (corChar != corAtual)
                {
                    corAtual = corChar;
                    sb.Append(@"\cf").Append(corAtual).Append(' ');
                }

                char c = texto[i];
                if (c == '\r')
                {
                    if (i + 1 < texto.Length && texto[i + 1] == '\n')
                        i++;
                    sb.Append(@"\par ");
                }
                else if (c == '\n')
                {
                    sb.Append(@"\par ");
                }
                else if (c == '\\')
                {
                    sb.Append(@"\\");
                }
                else if (c == '{')
                {
                    sb.Append(@"\{");
                }
                else if (c == '}')
                {
                    sb.Append(@"\}");
                }
                else if (c > 127)
                {
                    sb.Append(@"\u").Append((int)c).Append('?');
                }
                else
                {
                    sb.Append(c);
                }
            }

            sb.Append('}');
            return sb.ToString();
        }

        private static void PreencherCor(int[] destino, Group grupo, int corId)
        {
            if (!grupo.Success) return;
            PreencherIntervalo(destino, grupo.Index, grupo.Length, corId);
        }

        private static void PreencherCor(int[] destino, Capture captura, int corId)
        {
            if (captura == null || captura.Length <= 0) return;
            PreencherIntervalo(destino, captura.Index, captura.Length, corId);
        }

        private static void PreencherIntervalo(int[] destino, int index, int length, int corId)
        {
            int limite = Math.Min(index + length, destino.Length);
            for (int i = Math.Max(0, index); i < limite; i++)
                destino[i] = corId;
        }

        private void BtnProcessar_Click(object? sender, EventArgs e)
        {
            try
            {
                timerFormatacao.Stop();
                string entrada = rtbEntrada.Text.Trim();
                if (string.IsNullOrWhiteSpace(entrada))
                {
                    MessageBox.Show("Cole os dados antes de processar.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                tabResultado.TabPages.Clear();
                ultimoDestaqueIndex = -1;

                if (entrada.StartsWith("{") || entrada.StartsWith("["))
                    ProcessarJson(entrada);
                else
                    ProcessarXml(entrada);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro ao processar os dados:\n\n" + ex.Message, "Erro", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ProcessarXml(string xmlBruto)
        {
            string xmlNormalizado = NormalizarXml(xmlBruto);
            XDocument doc = XDocument.Parse(xmlNormalizado);
            XElement raiz = doc.Root ?? throw new InvalidOperationException("XML sem elemento raiz.");

            var grupos = raiz.Elements().GroupBy(x => x.Name.LocalName).ToList();

            if (grupos.Count == 0)
            {
                AdicionarAbaXml(raiz.Name.LocalName, new List<XElement> { raiz });
                return;
            }

            foreach (var grupo in grupos)
            {
                bool temNetos = grupo.First().Elements().Any(f => f.HasElements);
                if (!temNetos)
                {
                    AdicionarAbaXml(grupo.Key, grupo.ToList());
                }
                else
                {
                    var netos = grupo.SelectMany(el => el.Elements()).GroupBy(n => n.Name.LocalName).ToList();
                    foreach (var neto in netos) AdicionarAbaXml($"{grupo.Key}.{neto.Key}", neto.ToList());
                }
            }
        }

        private void AdicionarAbaXml(string titulo, List<XElement> elementos)
        {
            var colunas = new List<string>();
            foreach (var el in elementos)
            {
                foreach (var folha in el.DescendantsAndSelf().Where(x => !x.HasElements))
                {
                    if (!colunas.Contains(folha.Name.LocalName))
                        colunas.Add(folha.Name.LocalName);
                }
            }

            DataTable dt = new DataTable();
            foreach (var c in colunas) dt.Columns.Add(c, typeof(string));

            foreach (var el in elementos)
            {
                DataRow row = dt.NewRow();
                foreach (var folha in el.DescendantsAndSelf().Where(x => !x.HasElements))
                {
                    row[folha.Name.LocalName] = folha.Value?.Trim() ?? "";
                }
                dt.Rows.Add(row);
            }

            CriarAbaComGrid(titulo, elementos.Count, dt);
        }

        private void ProcessarJson(string json)
        {
            try
            {
                var options = new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };
                using var doc = JsonDocument.Parse(json, options);
                var raiz = doc.RootElement;

                if (raiz.ValueKind == JsonValueKind.Array)
                {
                    AdicionarAbaJson("Registros", raiz);
                }
                else if (raiz.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in raiz.EnumerateObject()) ProcessarNoJson(prop.Name, prop.Value);
                }
            }
            catch (JsonException jex)
            {
                string detalhe = jex.Message;
                long pos = jex.BytePositionInLine ?? 0;
                string trecho = "";

                if (json.Length > 0 && pos > 0 && pos < json.Length)
                {
                    int start = Math.Max(0, (int)pos - 60);
                    int len = Math.Min(120, json.Length - start);
                    trecho = json.Substring(start, len);
                }

                MessageBox.Show("O JSON colado parece estar incompleto ou malformado.\n\n" +
                    $"Erro técnico: {detalhe}\n\n" +
                    $"Último trecho lido:\n{trecho}", "Erro no JSON", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static string FormatarValorJson(JsonElement elemento)
        {
            if (elemento.ValueKind == JsonValueKind.Array)
            {
                var itens = elemento.EnumerateArray().ToList();
                // Se for lista de valores simples (ex: ["008", "009", "010"]), junta por vírgula sem quebras de linha
                if (itens.All(i => i.ValueKind != JsonValueKind.Object && i.ValueKind != JsonValueKind.Array))
                {
                    return string.Join(", ", itens.Select(i => i.ToString()));
                }
                return JsonSerializer.Serialize(elemento);
            }

            if (elemento.ValueKind == JsonValueKind.Object)
            {
                return JsonSerializer.Serialize(elemento);
            }

            return elemento.ToString();
        }

        private void ProcessarNoJson(string nome, JsonElement elemento)
        {
            if (elemento.ValueKind == JsonValueKind.Object)
            {
                AdicionarAbaJson(nome, elemento);
            }
            else if (elemento.ValueKind == JsonValueKind.Array)
            {
                var itens = elemento.EnumerateArray().ToList();
                if (itens.Count == 0 || itens.All(i => i.ValueKind != JsonValueKind.Object && i.ValueKind != JsonValueKind.Array))
                {
                    AdicionarAbaJson(nome, elemento);
                    return;
                }

                var subGrupos = new Dictionary<string, List<Dictionary<string, string>>>();
                var camposSimples = new List<Dictionary<string, string>>();

                foreach (var item in itens)
                {
                    if (item.ValueKind != JsonValueKind.Object) continue;

                    var itemProps = item.EnumerateObject().ToList();
                    bool temSubgrupo = itemProps.Any(p => p.Value.ValueKind == JsonValueKind.Object || p.Value.ValueKind == JsonValueKind.Array);

                    var dadosBase = new Dictionary<string, string>();
                    foreach (var p in itemProps)
                        if (p.Value.ValueKind != JsonValueKind.Object && p.Value.ValueKind != JsonValueKind.Array)
                            dadosBase[p.Name] = p.Value.ToString();

                    if (temSubgrupo)
                    {
                        foreach (var p in itemProps)
                        {
                            if (p.Value.ValueKind == JsonValueKind.Object || p.Value.ValueKind == JsonValueKind.Array)
                            {
                                if (!subGrupos.ContainsKey(p.Name)) subGrupos[p.Name] = new List<Dictionary<string, string>>();
                                if (p.Value.ValueKind == JsonValueKind.Array)
                                {
                                    foreach (var arrayItem in p.Value.EnumerateArray())
                                    {
                                        var linha = new Dictionary<string, string>(dadosBase);
                                        if (arrayItem.ValueKind == JsonValueKind.Object)
                                        {
                                            foreach (var arrayProp in arrayItem.EnumerateObject())
                                                linha[arrayProp.Name] = FormatarValorJson(arrayProp.Value);
                                        }
                                        else linha["Valor"] = arrayItem.ToString();
                                        subGrupos[p.Name].Add(linha);
                                    }
                                }
                                else
                                {
                                    var linha = new Dictionary<string, string>(dadosBase);
                                    foreach (var objProp in p.Value.EnumerateObject())
                                        linha[objProp.Name] = FormatarValorJson(objProp.Value);
                                    subGrupos[p.Name].Add(linha);
                                }
                            }
                        }
                    }
                    else camposSimples.Add(dadosBase);
                }

                foreach (var kvp in subGrupos) CriarTabelaDeDicionarios($"{nome}.{kvp.Key}", kvp.Value);
                if (camposSimples.Count > 0) CriarTabelaDeDicionarios($"{nome}.geral", camposSimples);
            }
            else
            {
                AdicionarAbaJson(nome, elemento);
            }
        }

        private void CriarTabelaDeDicionarios(string titulo, List<Dictionary<string, string>> linhas)
        {
            var dt = new DataTable();
            var colunas = new HashSet<string>();
            foreach (var linha in linhas)
                foreach (var k in linha.Keys) colunas.Add(k);

            var colunasOrdenadas = colunas.OrderBy(c => c == "dataVencimento" ? "" : c).ToList();
            foreach (var c in colunasOrdenadas) dt.Columns.Add(c, typeof(string));

            foreach (var linha in linhas)
            {
                var row = dt.NewRow();
                foreach (var k in linha.Keys) row[k] = linha[k];
                dt.Rows.Add(row);
            }

            CriarAbaComGrid(titulo, dt.Rows.Count, dt);
        }

        private void AdicionarAbaJson(string titulo, JsonElement elemento)
        {
            try
            {
                var dt = new DataTable();
                if (elemento.ValueKind == JsonValueKind.Array)
                {
                    var todasColunas = new HashSet<string>();
                    foreach (var item in elemento.EnumerateArray())
                        if (item.ValueKind == JsonValueKind.Object)
                            foreach (var prop in item.EnumerateObject()) todasColunas.Add(prop.Name);

                    foreach (var col in todasColunas) dt.Columns.Add(col, typeof(string));

                    foreach (var item in elemento.EnumerateArray())
                    {
                        if (item.ValueKind == JsonValueKind.Object)
                        {
                            var row = dt.NewRow();
                            foreach (var prop in item.EnumerateObject())
                                row[prop.Name] = FormatarValorJson(prop.Value);
                            dt.Rows.Add(row);
                        }
                        else
                        {
                            if (dt.Columns.Count == 0) dt.Columns.Add("Valor", typeof(string));
                            dt.Rows.Add(item.ToString());
                        }
                    }
                    if (dt.Rows.Count == 0) { dt.Columns.Add("Valor", typeof(string)); dt.Rows.Add("(vazio)"); }
                }
                else if (elemento.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in elemento.EnumerateObject()) dt.Columns.Add(prop.Name, typeof(string));
                    var row = dt.NewRow();
                    foreach (var prop in elemento.EnumerateObject())
                        row[prop.Name] = FormatarValorJson(prop.Value);
                    dt.Rows.Add(row);
                }
                else { dt.Columns.Add("Valor", typeof(string)); dt.Rows.Add(elemento.ToString()); }

                CriarAbaComGrid(titulo, dt.Rows.Count, dt);
            }
            catch (Exception ex)
            {
                var dtErro = new DataTable();
                dtErro.Columns.Add("Aviso", typeof(string));
                dtErro.Rows.Add("Não foi possível converter esta seção: " + ex.Message);
                CriarAbaComGrid(titulo + " (erro)", 1, dtErro);
            }
        }

        private void CriarAbaComGrid(string titulo, int qtdRegistros, DataTable dt)
        {
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                DataSource = dt,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                RowHeadersVisible = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells,
                BorderStyle = BorderStyle.None,
                SelectionMode = DataGridViewSelectionMode.CellSelect,
                MultiSelect = true,
                BackgroundColor = Dracula.Background,
                GridColor = Dracula.CurrentLine,
                Font = new Font("Consolas", 9),
                EnableHeadersVisualStyles = false
            };

            grid.ColumnHeaderMouseDoubleClick += (s, e) =>
            {
                var coluna = grid.Columns[e.ColumnIndex];
                if (coluna != null)
                {
                    coluna.Frozen = !coluna.Frozen;
                    if (coluna.Frozen)
                    {
                        coluna.HeaderCell.Style.BackColor = Dracula.Purple;
                        coluna.HeaderCell.Style.ForeColor = Dracula.Background;
                    }
                    else
                    {
                        coluna.HeaderCell.Style.BackColor = Dracula.Comment;
                        coluna.HeaderCell.Style.ForeColor = Dracula.Foreground;
                    }
                }
            };

            grid.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex >= 0)
                {
                    var cell = grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
                    string valor = cell.Value?.ToString() ?? "";
                    if (!string.IsNullOrWhiteSpace(valor) && valor != "(vazio)")
                    {
                        DestacarNoTexto(valor);
                    }
                }
            };

            grid.ColumnHeadersDefaultCellStyle.BackColor = Dracula.Comment;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Dracula.Foreground;
            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9, FontStyle.Bold);
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Dracula.Comment;
            grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Dracula.Foreground;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;

            grid.DefaultCellStyle.BackColor = Dracula.Background;
            grid.DefaultCellStyle.ForeColor = Dracula.Foreground;
            grid.DefaultCellStyle.SelectionBackColor = Dracula.Purple;
            grid.DefaultCellStyle.SelectionForeColor = Dracula.Background;

            grid.AlternatingRowsDefaultCellStyle.BackColor = Dracula.CurrentLine;
            grid.AlternatingRowsDefaultCellStyle.ForeColor = Dracula.Foreground;
            grid.AlternatingRowsDefaultCellStyle.SelectionBackColor = Dracula.Purple;
            grid.AlternatingRowsDefaultCellStyle.SelectionForeColor = Dracula.Background;

            var barra = new Panel { Dock = DockStyle.Bottom, Height = 38, Padding = new Padding(6, 4, 6, 4), BackColor = Dracula.Background };
            var lblInfo = new Label
            {
                Text = $"  {qtdRegistros} registro(s) • {dt.Columns.Count} coluna(s) (Dê duplo-clique na célula para localizar)",
                Dock = DockStyle.Left,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(0, 7, 0, 0),
                ForeColor = Dracula.Cyan,
                Font = new Font("Segoe UI", 9, FontStyle.Italic)
            };

            var painelBotoesAba = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Dracula.Background,
                Margin = new Padding(0),
                Padding = new Padding(0, 1, 0, 0)
            };

            var btnCopiar = new Button
            {
                Text = "Copiar tabela",
                Width = 125,
                Height = 26,
                Margin = new Padding(0, 0, 0, 0),
                FlatStyle = FlatStyle.Flat,
                BackColor = Dracula.Comment,
                ForeColor = Dracula.Foreground,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnCopiar.FlatAppearance.BorderSize = 0;
            btnCopiar.Click += (s, e) => CopiarDataTable(dt);

            var btnExportarCsv = new Button
            {
                Text = "Exportar CSV",
                Width = 120,
                Height = 26,
                Margin = new Padding(0, 0, 8, 0),
                FlatStyle = FlatStyle.Flat,
                BackColor = Dracula.Green,
                ForeColor = Dracula.Background,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnExportarCsv.FlatAppearance.BorderSize = 0;
            btnExportarCsv.Click += (s, e) => ExportarDataTableCsv(dt, titulo);

            painelBotoesAba.Controls.Add(btnCopiar);
            painelBotoesAba.Controls.Add(btnExportarCsv);

            barra.Controls.Add(painelBotoesAba);
            barra.Controls.Add(lblInfo);

            var pagina = new TabPage($"{titulo} ({qtdRegistros})")
            {
                Padding = new Padding(0),
                BackColor = Dracula.Background,
                ForeColor = Dracula.Foreground
            };
            pagina.Controls.Add(grid);
            pagina.Controls.Add(barra);

            tabResultado.TabPages.Add(pagina);
        }

        private void DestacarNoTexto(string textoBusca)
        {
            if (textoBusca.StartsWith("{") || textoBusca.StartsWith("["))
            {
                textoBusca = textoBusca.Trim(new char[] { '{', '}', '[', ']', '"', ' ', '\n', '\r', ':' });
            }

            // Se o texto veio formatado como "008, 009, 010", busca pelo primeiro item no JSON original
            if (textoBusca.Contains(", "))
            {
                textoBusca = textoBusca.Split(new[] { ", " }, StringSplitOptions.RemoveEmptyEntries)[0];
            }

            if (textoBusca.Length > 50) textoBusca = textoBusca.Substring(0, 50);
            if (string.IsNullOrEmpty(textoBusca)) return;

            processandoTexto = true;
            try
            {
                if (ultimoDestaqueIndex >= 0 && ultimoDestaqueIndex + ultimoDestaqueLength <= rtbEntrada.TextLength)
                {
                    rtbEntrada.Select(ultimoDestaqueIndex, ultimoDestaqueLength);
                    rtbEntrada.SelectionBackColor = ultimoDestaqueFundoOriginal;
                    rtbEntrada.SelectionColor = ultimoDestaqueCorOriginal;
                }

                int index = rtbEntrada.Text.IndexOf(textoBusca, StringComparison.Ordinal);

                if (index >= 0)
                {
                    rtbEntrada.Select(index, textoBusca.Length);
                    ultimoDestaqueIndex = index;
                    ultimoDestaqueLength = textoBusca.Length;
                    ultimoDestaqueCorOriginal = rtbEntrada.SelectionColor;
                    ultimoDestaqueFundoOriginal = rtbEntrada.SelectionBackColor;

                    rtbEntrada.SelectionBackColor = Dracula.Yellow;
                    rtbEntrada.SelectionColor = Dracula.Background;
                    rtbEntrada.Select(index, textoBusca.Length);
                    rtbEntrada.ScrollToCaret();

                    lblStatus.Text = $"✔ Localizado: \"{textoBusca}\"";
                    lblStatus.ForeColor = Dracula.Green;
                }
                else
                {
                    ultimoDestaqueIndex = -1;
                    lblStatus.Text = "Texto não encontrado no original.";
                    lblStatus.ForeColor = Dracula.Orange;
                }
            }
            finally
            {
                processandoTexto = false;
            }
        }

        private void CopiarDataTable(DataTable dt)
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine(string.Join("\t", dt.Columns.Cast<DataColumn>().Select(c => c.ColumnName)));
                foreach (DataRow row in dt.Rows)
                    sb.AppendLine(string.Join("\t", row.ItemArray.Select(v => (v?.ToString() ?? "").Replace("\r\n", " ").Replace("\n", " "))));

                Clipboard.SetText(sb.ToString());
                lblStatus.Text = "✔ Tabela copiada para a área de transferência";
                lblStatus.ForeColor = Dracula.Green;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Falha ao copiar: " + ex.Message, "Erro", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ExportarDataTableCsv(DataTable dt, string nomeAba)
        {
            try
            {
                string nomeLimpo = string.Concat(nomeAba.Split(Path.GetInvalidFileNameChars())).Trim();
                if (string.IsNullOrWhiteSpace(nomeLimpo)) nomeLimpo = "dados";

                using var sfd = new SaveFileDialog
                {
                    Title = "Exportar tabela para CSV",
                    Filter = "Arquivo CSV (*.csv)|*.csv|Todos os arquivos (*.*)|*.*",
                    DefaultExt = "csv",
                    FileName = $"{nomeLimpo}.csv"
                };

                if (sfd.ShowDialog() != DialogResult.OK) return;

                const char separador = ';';
                var sb = new StringBuilder();

                sb.AppendLine(string.Join(separador, dt.Columns.Cast<DataColumn>().Select(c => EscaparCsv(c.ColumnName, separador))));

                foreach (DataRow row in dt.Rows)
                {
                    sb.AppendLine(string.Join(separador, row.ItemArray.Select(v => EscaparCsv(v?.ToString() ?? "", separador))));
                }

                File.WriteAllText(sfd.FileName, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

                lblStatus.Text = $"✔ CSV exportado: {Path.GetFileName(sfd.FileName)}";
                lblStatus.ForeColor = Dracula.Green;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Falha ao exportar CSV: " + ex.Message, "Erro", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static string EscaparCsv(string valor, char separador)
        {
            if (string.IsNullOrEmpty(valor)) return "";

            // Remove eventuais quebras de linha residuais para manter cada registro em uma única linha no CSV
            string limpo = valor.Replace("\r\n", " ").Replace("\n", " ").Replace("\r", " ").Trim();

            bool precisaAspas = limpo.Contains(separador) || limpo.Contains('"');

            if (precisaAspas)
                return $"\"{limpo.Replace("\"", "\"\"")}\"";

            return limpo;
        }

        private void AplicarTemaDracula()
        {
            tabResultado.DrawMode = TabDrawMode.OwnerDrawFixed;
            tabResultado.Multiline = true;
            tabResultado.ItemSize = new Size(150, 34);
            tabResultado.SizeMode = TabSizeMode.Fixed;
            tabResultado.Padding = new Point(14, 4);
            tabResultado.Appearance = TabAppearance.Normal;

            int hoverIndex = -1;

            tabResultado.DrawItem += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                var tabRect = tabResultado.GetTabRect(e.Index);
                bool selecionada = (e.Index == tabResultado.SelectedIndex);
                bool hover = (e.Index == hoverIndex);

                Color fundo = selecionada ? Dracula.CurrentLine : (hover ? Dracula.CurrentLine : Dracula.Background);
                Color texto = selecionada ? Dracula.Pink : (hover ? Dracula.Foreground : Dracula.Comment);

                using (var path = ArredondarTopo(tabRect, 6))
                using (var brush = new SolidBrush(fundo))
                    g.FillPath(brush, path);

                if (selecionada)
                {
                    using var caneta = new Pen(Dracula.Purple, 2);
                    g.DrawLine(caneta, tabRect.Left + 6, tabRect.Bottom - 1, tabRect.Right - 6, tabRect.Bottom - 1);
                }

                string tituloAba = tabResultado.TabPages[e.Index].Text;
                using var fonte = new Font("Segoe UI", 9, selecionada ? FontStyle.Bold : FontStyle.Regular);
                using var pincel = new SolidBrush(texto);

                var rectTexto = new Rectangle(tabRect.X + 2, tabRect.Y, tabRect.Width - 4, tabRect.Height);

                var formato = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center,
                    Trimming = StringTrimming.EllipsisCharacter
                };

                g.DrawString(tituloAba, fonte, pincel, rectTexto, formato);
            };

            tabResultado.MouseMove += (s, e) =>
            {
                for (int i = 0; i < tabResultado.TabPages.Count; i++)
                {
                    if (tabResultado.GetTabRect(i).Contains(e.Location))
                    {
                        if (hoverIndex != i)
                        {
                            hoverIndex = i;
                            tabResultado.Invalidate();
                        }
                        return;
                    }
                }
                if (hoverIndex != -1)
                {
                    hoverIndex = -1;
                    tabResultado.Invalidate();
                }
            };

            tabResultado.MouseLeave += (s, e) =>
            {
                if (hoverIndex != -1)
                {
                    hoverIndex = -1;
                    tabResultado.Invalidate();
                }
            };

            tabResultado.SelectedIndexChanged += (s, e) => tabResultado.Invalidate();
        }

        private static GraphicsPath ArredondarTopo(Rectangle r, int raio)
        {
            var path = new GraphicsPath();
            int d = raio * 2;
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddLine(r.Right, r.Top + raio, r.Right, r.Bottom);
            path.AddLine(r.Right, r.Bottom, r.Left, r.Bottom);
            path.AddLine(r.Left, r.Bottom, r.Left, r.Top + raio);
            path.CloseFigure();
            return path;
        }

        private static string NormalizarXml(string xml)
        {
            return xml
                .Replace("&lt;", "<")
                .Replace("&gt;", ">")
                .Replace("&quot;", "\"")
                .Replace("&apos;", "'")
                .Replace("&amp;", "&")
                .Trim();
        }
    }
}