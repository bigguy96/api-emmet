using Microsoft.OpenApi;
using SampleApi.Subscriptions;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
builder.Services.AddSingleton<SubscriptionStore>();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi(options =>
{
    options.AddSchemaTransformer((schema, context, _) =>
    {
        if (context.JsonTypeInfo.Type == typeof(UpdateSubscriptionPreferencesRequest))
        {
            // The controller accepts either property. Omitted and null values both leave a preference unchanged.
            schema.Required?.Remove("dailyForecasts");
            schema.Required?.Remove("severeWeatherAlerts");
            if (schema.Required?.Count == 0)
            {
                schema.Required = null;
            }
        }

        return Task.CompletedTask;
    });
    options.AddOperationTransformer((operation, _, _) =>
    {
        if (operation.OperationId == "CreateSubscription" &&
            operation.Responses?.TryGetValue("201", out var response) == true &&
            response is OpenApiResponse created)
        {
            created.Headers ??= new Dictionary<string, IOpenApiHeader>(StringComparer.OrdinalIgnoreCase);
            created.Headers["Location"] = new OpenApiHeader
            {
                Description = "URI of the created subscription.",
                Required = true,
                Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "uri-reference" }
            };
        }

        return Task.CompletedTask;
    });
});
builder.Services.AddOpenApi("transfers", options =>
{
    options.ShouldInclude = description => description.GroupName == "transfers";
    options.AddOperationTransformer((operation, _, _) =>
    {
        TransferExamples.Describe(operation);
        return Task.CompletedTask;
    });
    options.AddDocumentTransformer((document, _, _) =>
    {
        TransferExamples.DescribeSecurity(document);
        return Task.CompletedTask;
    });
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("../openapi/v1.json", "Sample API v1"));
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();
TransferExamples.Map(app);

app.Run();
