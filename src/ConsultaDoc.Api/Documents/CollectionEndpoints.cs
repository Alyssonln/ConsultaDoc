using ConsultaDoc.Application.Documents;
using ConsultaDoc.Domain;

namespace ConsultaDoc.Api.Documents;

public sealed record CollectionRequest(string? Nome);

/// <summary><paramref name="ColecaoId"/> nulo deixa o documento sem coleção.</summary>
public sealed record MoveDocumentRequest(Guid? ColecaoId);

/// <summary>O contrato JSON de uma coleção. O front tem a mesma forma em <c>CollectionItem</c>.</summary>
public sealed record CollectionResponse(Guid Id, string Nome)
{
    public static CollectionResponse From(Collection collection) => new(collection.Id, collection.Name);
}

public static class CollectionEndpoints
{
    public static void MapCollections(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/collections");

        group.MapGet("", async (ICollectionRepository collections, CancellationToken ct) =>
            (await collections.ListAsync(ct)).Select(CollectionResponse.From));

        group.MapPost("", async (CollectionRequest request, ICollectionRepository collections, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Nome))
                return NameRequired();

            var collection = new Collection(request.Nome.Trim());
            await collections.AddAsync(collection, ct);
            return Results.Created((string?)null, CollectionResponse.From(collection));
        }).RequireAuthorization();

        group.MapPut("{id:guid}", async (Guid id, CollectionRequest request, ICollectionRepository collections, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Nome))
                return NameRequired();

            return await collections.RenameAsync(id, request.Nome.Trim(), ct) ? Results.NoContent() : Results.NotFound();
        }).RequireAuthorization();

        group.MapDelete("{id:guid}", async (Guid id, ICollectionRepository collections, CancellationToken ct) =>
        {
            await collections.RemoveAsync(id, ct);
            return Results.NoContent();
        }).RequireAuthorization();

        app.MapPut("/documents/{id:guid}/collection", async (
            Guid id, MoveDocumentRequest request, IDocumentRepository documents, CancellationToken ct) =>
            await documents.MoveToCollectionAsync(id, request.ColecaoId, ct) ? Results.NoContent() : Results.NotFound())
            .RequireAuthorization();
    }

    private static IResult NameRequired() => Results.Problem("Escreva o nome da coleção.", statusCode: StatusCodes.Status400BadRequest);
}
