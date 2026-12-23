// PROTÓTIPO DESCARTÁVEL — ticket "Telas da interface" (#14). Dados falsos, tudo em memória, sem backend.
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace ConsultaDoc.Web.Prototipo.Prototipo;

public enum DocStatus { Processando, Pronto, Erro }
public enum ScopeType { Todos, Colecao, Documento }
public enum Phase { Pensando, Streaming, Final, Erro }
public enum AnswerStatus { Respondida, NaoConsta, SemDocumentos }

public class Collection { public required string Id; public required string Name; }
public class Doc { public required string Id; public required string Title; public string? CollectionId; public DocStatus Status; public int Pages; public string? Error; }
public record SentChunk(string DocId, int Page, string Text);
public record Citation(int Numero, string DocId, int Page, string Text);
public record Scope(ScopeType Type, string? Id);
public record PdfView(string DocId, int Page, string Highlight, int? CiteIndex);

public class Answer
{
    public Phase Phase;
    public string Text = "";
    public AnswerStatus Status;
    public List<Citation> Citations = [];
    public bool SemCitacao;
    public string? Modelo;
    public int? Tokens;
    public long Ms;
    public string Question = "";
    public string ScopeLabel = "";
}

public record Scenario(string Key, string Label, string? Raw);

public class AppState
{
    public event Action? Changed;
    public void Notify() => Changed?.Invoke();

    public List<Collection> Collections { get; } =
    [
        new() { Id = "c1", Name = "Segurança do trabalho" },
        new() { Id = "c2", Name = "Licitações e concursos" },
    ];

    public List<Doc> Docs { get; } =
    [
        new() { Id = "d1", Title = "NR-12 — Segurança no Trabalho em Máquinas e Equipamentos", CollectionId = "c1", Status = DocStatus.Pronto, Pages = 112 },
        new() { Id = "d2", Title = "NR-6 — Equipamento de Proteção Individual", CollectionId = "c1", Status = DocStatus.Pronto, Pages = 18 },
        new() { Id = "d3", Title = "Lei 14.133/2021 — Licitações e Contratos", CollectionId = "c2", Status = DocStatus.Pronto, Pages = 96 },
        new() { Id = "d4", Title = "Edital — Concurso TRT 2026", CollectionId = "c2", Status = DocStatus.Pronto, Pages = 64 },
        new() { Id = "d5", Title = "Manual do Servidor 2026", Status = DocStatus.Processando, Pages = 230 },
        new() { Id = "d6", Title = "Contrato digitalizado", Status = DocStatus.Erro, Pages = 12, Error = "O PDF não tem texto (parece escaneado)." },
    ];

    public List<string> Suggestions { get; } =
    [
        "Qual o prazo para recurso no edital do TRT?",
        "O que a NR-12 exige das proteções móveis?",
        "Quando o uso de EPI é obrigatório?",
        "Qual o prazo de recurso na Lei 14.133?",
    ];

    // os 8 trechos "enviados ao LLM", numerados como o LLM os vê
    static readonly Dictionary<int, SentChunk> Sent = new()
    {
        [1] = new("d4", 41, "Caberá recurso contra o resultado preliminar da prova objetiva no prazo de 2 (dois) dias úteis, contados do dia subsequente ao da divulgação, exclusivamente pelo sistema eletrônico."),
        [2] = new("d3", 72, "Art. 165. Dos atos da Administração decorrentes da aplicação desta Lei cabem recurso, no prazo de 3 (três) dias úteis, contado da data de intimação ou de lavratura da ata."),
        [3] = new("d4", 42, "Os recursos deverão ser fundamentados, com argumentação lógica e consistente, sendo indeferidos liminarmente os interpostos fora do prazo."),
        [4] = new("d2", 3, "Cabe ao empregador quanto ao EPI: adquirir o adequado ao risco de cada atividade e exigir seu uso."),
        [5] = new("d1", 17, "12.5.2 As proteções devem ser projetadas e construídas de modo a atender aos requisitos de resistência, fixação firme e garantia de que não possam ser burladas."),
        [6] = new("d1", 9, "12.4.1 As zonas de perigo das máquinas e equipamentos devem possuir sistemas de segurança, caracterizados por proteções fixas, proteções móveis e dispositivos de segurança interligados."),
        [7] = new("d1", 16, "12.5.1 As proteções móveis devem ser associadas a dispositivos de intertravamento que impeçam o funcionamento da máquina enquanto a proteção estiver aberta."),
        [8] = new("d3", 12, "Art. 18. A fase preparatória do processo licitatório é caracterizada pelo planejamento."),
    };

    public List<Scenario> Scenarios { get; } =
    [
        new("respondida", "Respondida (completa)", "O prazo para recurso contra o resultado preliminar da prova objetiva é de **2 dias úteis**, contados do dia seguinte à divulgação, apenas pelo sistema eletrônico [1]. Recursos fora do prazo são indeferidos liminarmente [3].\n\nSobre máquinas, a NR-12 exige que as zonas de perigo tenham:\n- proteções fixas ou móveis [6];\n- intertravamento nas proteções móveis, impedindo o funcionamento com a proteção aberta [7];\n- proteções resistentes e que não possam ser burladas [5] [12]."),
        new("parcial", "Respondida (parcial)", "O prazo para recurso contra o resultado preliminar é de **2 dias úteis** [1]. A informação sobre a taxa para interpor recurso não consta nos documentos."),
        new("semcitacao", "Respondida sem citação válida", "O prazo para recurso é de dois dias úteis após a divulgação do resultado preliminar."),
        new("naoconsta", "Não consta (portão)", null),
        new("semdocs", "Escopo sem documentos prontos", null),
        new("erro", "Erro no meio do streaming", "O prazo para recurso contra o resultado preliminar da prova objetiva é de 2 dias úteis, contados do dia seguinte à divulgação [1], e os recursos fora do prazo serão"),
    ];

    public string ScenarioKey { get; set; } = "respondida";
    public bool IsAdmin { get; set; }
    public bool Waking { get; set; } = true;
    public Scope Scope { get; set; } = new(ScopeType.Todos, null);
    public string Question { get; set; } = "Qual o prazo para recurso no edital do TRT e o que a NR-12 exige das proteções de máquinas?";
    public Answer? Answer { get; private set; }
    public PdfView? Pdf { get; set; }

    public Doc DocById(string id) => Docs.First(d => d.Id == id);
    public Collection ColById(string id) => Collections.First(c => c.Id == id);

    public string ScopeLabel => Scope.Type switch
    {
        ScopeType.Todos => "Todos os documentos",
        ScopeType.Colecao => ColById(Scope.Id!).Name,
        _ => DocById(Scope.Id!).Title,
    };

    IEnumerable<Doc> ScopeDocs() => Scope.Type switch
    {
        ScopeType.Todos => Docs,
        ScopeType.Colecao => Docs.Where(d => d.CollectionId == Scope.Id),
        _ => Docs.Where(d => d.Id == Scope.Id),
    };

    public void SetScope(Scope s) { Scope = s; Notify(); }

    public async Task SimulateWakingAsync()
    {
        Waking = true; Notify();
        await Task.Delay(2500);
        Waking = false; Notify();
    }

    CancellationTokenSource? _cts;

    public async Task AskAsync()
    {
        _cts?.Cancel();
        var cts = _cts = new CancellationTokenSource();
        Pdf = null;
        var sc = Scenarios.First(s => s.Key == ScenarioKey);
        var sw = Stopwatch.StartNew();
        var a = new Answer { Question = Question, ScopeLabel = ScopeLabel };

        if (ScenarioKey == "semdocs" || !ScopeDocs().Any(d => d.Status == DocStatus.Pronto))
        {
            a.Phase = Phase.Final; a.Status = AnswerStatus.SemDocumentos; a.Text = "Não há documentos prontos neste escopo.";
            Answer = a; Notify(); return;
        }
        if (ScenarioKey == "naoconsta")
        {
            a.Phase = Phase.Final; a.Status = AnswerStatus.NaoConsta; a.Text = "A informação não consta nos documentos.";
            a.Modelo = "Portão (sem LLM)"; a.Ms = 180;
            Answer = a; Notify(); return;
        }

        a.Phase = Phase.Pensando; Answer = a; Notify();
        try
        {
            await Task.Delay(900, cts.Token); // "raciocínio" antes do 1º pedaço
            a.Phase = Phase.Streaming;
            var words = Regex.Split(sc.Raw!, @"(\s+)");
            for (var i = 0; i < words.Length; i += 3)
            {
                if (ScenarioKey == "erro" && i > words.Length * 0.8)
                {
                    a.Phase = Phase.Erro; a.Text = ""; Notify(); return;
                }
                a.Text += string.Concat(words.Skip(i).Take(3));
                Notify();
                await Task.Delay(40, cts.Token);
            }
            var (text, cits) = Finalize(sc.Raw!);
            a.Text = text; a.Citations = cits; a.SemCitacao = cits.Count == 0;
            a.Status = AnswerStatus.Respondida; a.Phase = Phase.Final;
            a.Modelo = "Gemini 3.8 Flash"; a.Tokens = 3412; a.Ms = sw.ElapsedMilliseconds;
            Notify();
        }
        catch (TaskCanceledException) { }
    }

    // validação final: remove marcadores fora de [1]–[8] e renumera pela 1ª aparição
    static (string, List<Citation>) Finalize(string raw)
    {
        var order = new List<int>();
        var text = Regex.Replace(raw, @"\s*\[(\d+)\]", m =>
        {
            var n = int.Parse(m.Groups[1].Value);
            if (!Sent.ContainsKey(n)) return "";
            if (!order.Contains(n)) order.Add(n);
            return $" [{order.IndexOf(n) + 1}]";
        });
        text = Regex.Replace(text, @"(\[\d+\])(\s*\1)+", "$1");
        var cits = order.Select((n, i) => new Citation(i + 1, Sent[n].DocId, Sent[n].Page, Sent[n].Text)).ToList();
        return (text, cits);
    }

    public void OpenCitation(int numero)
    {
        if (Answer is null) return;
        var idx = Answer.Citations.FindIndex(c => c.Numero == numero);
        if (idx < 0) return;
        var c = Answer.Citations[idx];
        Pdf = new PdfView(c.DocId, c.Page, c.Text, idx); Notify();
    }

    public void MoveCitation(int delta)
    {
        if (Answer is null || Pdf?.CiteIndex is null || Answer.Citations.Count == 0) return;
        var n = Answer.Citations.Count;
        OpenCitation(Answer.Citations[((Pdf.CiteIndex.Value + delta) % n + n) % n].Numero);
    }

    public void OpenDocument(string docId) { Pdf = new PdfView(docId, 1, "", null); Notify(); }
    public void ClosePdf() { Pdf = null; Notify(); }
    public void Reset() { _cts?.Cancel(); Answer = null; Pdf = null; Notify(); }

    // ===== administração =====
    public async Task UploadAsync(string fileName, long size)
    {
        var d = new Doc { Id = "n" + Guid.NewGuid().ToString("N")[..6], Title = Path.GetFileNameWithoutExtension(fileName), Status = DocStatus.Processando, Pages = 40 };
        Docs.Add(d); Notify();
        await Task.Delay(5000);
        d.Status = DocStatus.Pronto; Notify();
    }

    public void DeleteDoc(string id)
    {
        Docs.RemoveAll(d => d.Id == id);
        if (Scope.Id == id) Scope = new(ScopeType.Todos, null);
        if (Pdf?.DocId == id) Pdf = null;
        Notify();
    }

    public void MoveDoc(string docId, string? collectionId) { DocById(docId).CollectionId = collectionId; Notify(); }

    public void AddCollection(string name) { Collections.Add(new() { Id = "c" + Guid.NewGuid().ToString("N")[..6], Name = name }); Notify(); }

    public void RenameCollection(string id, string name) { ColById(id).Name = name; Notify(); }

    public void DeleteCollection(string id)
    {
        foreach (var d in Docs.Where(d => d.CollectionId == id)) d.CollectionId = null; // documentos ficam sem coleção
        Collections.RemoveAll(c => c.Id == id);
        if (Scope.Type == ScopeType.Colecao && Scope.Id == id) Scope = new(ScopeType.Todos, null);
        Notify();
    }
}
