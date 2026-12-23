// SONDA DESCARTÁVEL — ticket "Criar chaves do Gemini e do Groq e medir cotas e compatibilidade reais" (#17).
// Lê as chaves dos User Secrets (Gemini:ApiKey, Groq:ApiKey) e NUNCA as imprime.
// Uso: dotnet run -- [gemini|groq|todos]
#pragma warning disable MEAI001
using System.ClientModel;
using System.Diagnostics;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OpenAI;

var cfg = new ConfigurationBuilder().AddUserSecrets<Program>().Build();
var alvo = args.FirstOrDefault() ?? "todos";
var resultados = new List<(string Teste, bool Ok, string Detalhe)>();

void Registrar(string teste, bool ok, string detalhe)
{
    resultados.Add((teste, ok, detalhe));
    Console.WriteLine($"{(ok ? "PASSOU" : "FALHOU")} | {teste} | {detalhe}");
}

async Task Tentar(string teste, Func<Task<string>> f)
{
    try { Registrar(teste, true, await f()); }
    catch (Exception e) { Registrar(teste, false, $"{e.GetType().Name}: {Resumo(e.Message)}"); }
}

static string Resumo(string s) => s.Replace("\n", " ").Length > 300 ? s.Replace("\n", " ")[..300] + "…" : s.Replace("\n", " ");

static OpenAIClient Cliente(string chave, string url) =>
    new(new ApiKeyCredential(chave), new OpenAIClientOptions { Endpoint = new Uri(url) });

static string Uso(UsageDetails? u) => u is null ? "usage AUSENTE" : $"entrada={u.InputTokenCount?.ToString() ?? "null"} saída={u.OutputTokenCount?.ToString() ?? "null"} total={u.TotalTokenCount?.ToString() ?? "null"}";

const string Sistema = "Responda em português usando apenas os trechos numerados. Marque cada frase com o número do trecho, como [1]. Se a resposta não estiver nos trechos, responda exatamente: A informação não consta nos documentos.";
const string Usuario = "Trechos:\n[1] (Edital, p. 41) Caberá recurso contra o resultado preliminar no prazo de 2 dias úteis.\n[2] (NR-12, p. 16) As proteções móveis devem ter intertravamento.\n\nPergunta: Qual o prazo para recurso?";

async Task TestarChat(string nome, IChatClient chat)
{
    var msgs = new List<ChatMessage> { new(ChatRole.System, Sistema), new(ChatRole.User, Usuario) };

    await Tentar($"{nome} chat sem streaming", async () =>
    {
        var sw = Stopwatch.StartNew();
        var r = await chat.GetResponseAsync(msgs);
        return $"{sw.ElapsedMilliseconds} ms | modelo={r.ModelId} | {Uso(r.Usage)} | texto=\"{Resumo(r.Text)}\"";
    });

    await Tentar($"{nome} chat com streaming", async () =>
    {
        var sw = Stopwatch.StartNew();
        long? primeiro = null; var texto = ""; UsageDetails? uso = null; var pedacos = 0;
        await foreach (var up in chat.GetStreamingResponseAsync(msgs))
        {
            if (!string.IsNullOrEmpty(up.Text)) { primeiro ??= sw.ElapsedMilliseconds; texto += up.Text; pedacos++; }
            foreach (var c in up.Contents.OfType<UsageContent>()) uso = c.Details;
        }
        return $"1º pedaço em {primeiro} ms, total {sw.ElapsedMilliseconds} ms, {pedacos} pedaços | {Uso(uso)} | texto=\"{Resumo(texto)}\"";
    });

    await Tentar($"{nome} 'não consta'", async () =>
    {
        var r = await chat.GetResponseAsync([new(ChatRole.System, Sistema), new(ChatRole.User, Usuario.Replace("Qual o prazo para recurso?", "Qual é a capital da França?"))]);
        var exato = r.Text.Trim().TrimEnd('.') == "A informação não consta nos documentos";
        return $"frase exata={exato} | texto=\"{Resumo(r.Text)}\"";
    });
}

if (alvo is "gemini" or "todos")
{
    var chave = cfg["Gemini:ApiKey"];
    if (string.IsNullOrWhiteSpace(chave)) Registrar("Gemini", false, "chave ausente: rode dotnet user-secrets set \"Gemini:ApiKey\" \"...\"");
    else
    {
        var cli = Cliente(chave, "https://generativelanguage.googleapis.com/v1beta/openai/");
        foreach (var modelo in new[] { "gemini-embedding-001", "gemini-embedding-2" })
        {
            foreach (int? dims in new int?[] { null, 768, 1536 })
            {
                await Tentar($"Gemini embedding {modelo} dims={dims?.ToString() ?? "padrão"} (SDK manda base64)", async () =>
                {
                    var gen = cli.GetEmbeddingClient(modelo).AsIEmbeddingGenerator();
                    var r = await gen.GenerateAsync(["O prazo para recurso é de 2 dias úteis.", "Proteções móveis exigem intertravamento."],
                        new EmbeddingGenerationOptions { Dimensions = dims });
                    var v = r[0].Vector;
                    var norma = Math.Sqrt(v.ToArray().Sum(x => (double)x * x));
                    if (dims is int d && v.Length != d) throw new Exception($"pedido {d}, veio {v.Length}");
                    return $"{r.Count} vetores de {v.Length} dims | norma={norma:F3} | {Uso(r.Usage)}";
                });
            }
        }
        await TestarChat("Gemini gemini-3.8-flash", cli.GetChatClient("gemini-3.8-flash").AsIChatClient());
        await TestarChat("Gemini gemini-3.5-flash-lite", cli.GetChatClient("gemini-3.5-flash-lite").AsIChatClient());
    }
}

if (alvo is "groq" or "todos")
{
    var chave = cfg["Groq:ApiKey"];
    if (string.IsNullOrWhiteSpace(chave)) Registrar("Groq", false, "chave ausente: rode dotnet user-secrets set \"Groq:ApiKey\" \"...\"");
    else
    {
        var cli = Cliente(chave, "https://api.groq.com/openai/v1");
        await TestarChat("Groq openai/gpt-oss-120b", cli.GetChatClient("openai/gpt-oss-120b").AsIChatClient());
    }
}

await Tentar("MEAI OrderedFailoverChatClient existe em 11.1.0", () =>
{
    var t = typeof(ChatClientBuilder).Assembly.GetTypes().FirstOrDefault(x => x.Name.Contains("Failover"));
    return Task.FromResult(t is null ? throw new Exception("tipo não encontrado") : t.FullName!);
});

Console.WriteLine($"\nResumo: {resultados.Count(r => r.Ok)}/{resultados.Count} passaram.");
