using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Car.Api.Contracts;
using Car.Api.Data;
using Car.Api.Security;
using Car.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpContextAccessor();
builder.Services.Configure<Microsoft.AspNetCore.Http.Json.JsonOptions>(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "CAR MVP API",
        Version = "v1",
        Description = "JWT-secured corrective action request API with audit history and attachment management."
    });

    var bearerScheme = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter a valid JWT bearer token."
    };

    options.AddSecurityDefinition("Bearer", bearerScheme);
    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
});

builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey));

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidAudience = jwtOptions.Audience,
            IssuerSigningKey = signingKey,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });

builder.Services.AddAuthorization();
builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = AttachmentValidationService.MaxMultipartRequestBytes;
});

var connectionString = builder.Configuration.GetConnectionString("CarDb")
    ?? "Server=(localdb)\\MSSQLLocalDB;Database=CarMvpDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true";

builder.Services.AddDbContext<CarDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy
            .WithOrigins("http://localhost:4200", "https://localhost:4200")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

builder.Services.AddScoped<PasswordService>();
builder.Services.AddScoped<JwtTokenService>();
builder.Services.AddScoped<CurrentUserService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<CarService>();
builder.Services.AddSingleton<AttachmentValidationService>();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "CAR MVP API v1");
    options.RoutePrefix = "swagger";
    options.DocumentTitle = "CAR MVP Swagger";
});

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
        var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("GlobalExceptionHandler");

        ProblemDetails problem;
        switch (exception)
        {
            case HttpProblemException httpProblem:
                context.Response.StatusCode = httpProblem.StatusCode;
                problem = new ProblemDetails
                {
                    Status = httpProblem.StatusCode,
                    Title = httpProblem.Title,
                    Detail = httpProblem.Detail,
                    Instance = context.Request.Path
                };
                logger.LogWarning(exception, "Handled problem response for {Path}", context.Request.Path);
                break;
            case BadHttpRequestException badRequest:
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                problem = new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Invalid request",
                    Detail = badRequest.Message,
                    Instance = context.Request.Path
                };
                logger.LogWarning(exception, "Bad request for {Path}", context.Request.Path);
                break;
            default:
                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                problem = new ProblemDetails
                {
                    Status = StatusCodes.Status500InternalServerError,
                    Title = "Unexpected error",
                    Detail = "An unexpected server error occurred.",
                    Instance = context.Request.Path
                };
                logger.LogError(exception, "Unhandled exception for {Path}", context.Request.Path);
                break;
        }

        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsJsonAsync(problem);
    });
});
app.UseHttpsRedirection();
app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }))
    .AllowAnonymous()
    .WithTags("System")
    .WithName("HealthCheck");

app.MapPost("/auth/login", async (LoginRequest request, AuthService authService, CancellationToken cancellationToken) =>
    Results.Ok(await authService.LoginAsync(request, cancellationToken)))
    .AllowAnonymous()
    .WithTags("Authentication")
    .WithName("Login")
    .Produces<LoginResponse>()
    .ProducesProblem(StatusCodes.Status400BadRequest)
    .ProducesProblem(StatusCodes.Status401Unauthorized);

app.MapGet("/auth/users", async (AuthService authService, CancellationToken cancellationToken) =>
        Results.Ok(await authService.GetUsersAsync(cancellationToken)))
    .RequireAuthorization()
    .WithTags("Authentication")
    .WithName("GetUsers")
    .Produces<IReadOnlyList<UserSummaryResponse>>()
    .ProducesProblem(StatusCodes.Status401Unauthorized)
    .ProducesProblem(StatusCodes.Status403Forbidden);

var cars = app.MapGroup("/api/v1/cars")
    .RequireAuthorization()
    .WithTags("Cars");

cars.MapGet("/summary", async (CarService carService, CancellationToken cancellationToken) =>
        Results.Ok(await carService.GetSummaryAsync(cancellationToken)))
    .WithName("GetCarSummary")
    .Produces<DashboardSummaryResponse>();

cars.MapGet("", async (string? status, string? severity, string? plant, string? search, bool? overdue, CarService carService, CancellationToken cancellationToken) =>
        Results.Ok(await carService.ListAsync(status, severity, plant, search, overdue, cancellationToken)))
    .WithName("ListCars")
    .Produces<IReadOnlyList<CarListItemResponse>>();

cars.MapGet("/{id:guid}", async (Guid id, CarService carService, CancellationToken cancellationToken) =>
        Results.Ok(await carService.GetByIdAsync(id, cancellationToken)))
    .WithName("GetCarById")
    .Produces<CarDetailResponse>()
    .ProducesProblem(StatusCodes.Status404NotFound);

cars.MapPost("", async (CreateCarRequest request, CarService carService, CancellationToken cancellationToken) =>
    {
        var created = await carService.CreateAsync(request, cancellationToken);
        return Results.Created($"/api/v1/cars/{created.Id}", created);
    })
    .WithName("CreateCar")
    .Produces<CarDetailResponse>(StatusCodes.Status201Created)
    .ProducesProblem(StatusCodes.Status400BadRequest)
    .ProducesProblem(StatusCodes.Status401Unauthorized)
    .ProducesProblem(StatusCodes.Status403Forbidden);

cars.MapPut("/{id:guid}", async (Guid id, UpdateCarRequest request, CarService carService, CancellationToken cancellationToken) =>
        Results.Ok(await carService.UpdateAsync(id, request, cancellationToken)))
    .WithName("UpdateCar")
    .Produces<CarDetailResponse>()
    .ProducesProblem(StatusCodes.Status400BadRequest)
    .ProducesProblem(StatusCodes.Status403Forbidden)
    .ProducesProblem(StatusCodes.Status404NotFound)
    .ProducesProblem(StatusCodes.Status409Conflict);

cars.MapPost("/{id:guid}/transitions", async (Guid id, TransitionCarRequest request, CarService carService, CancellationToken cancellationToken) =>
        Results.Ok(await carService.TransitionAsync(id, request, cancellationToken)))
    .WithName("TransitionCar")
    .Produces<CarDetailResponse>()
    .ProducesProblem(StatusCodes.Status400BadRequest)
    .ProducesProblem(StatusCodes.Status403Forbidden)
    .ProducesProblem(StatusCodes.Status404NotFound)
    .ProducesProblem(StatusCodes.Status409Conflict);

cars.MapPost("/{id:guid}/attachments", async (Guid id, IFormFile file, CarService carService, CancellationToken cancellationToken) =>
    {
        if (file.Length <= 0)
        {
            throw new HttpProblemException(StatusCodes.Status400BadRequest, "Attachment missing", "Select a file to upload.");
        }

        if (file.Length > AttachmentValidationService.MaxFileSizeBytes)
        {
            throw new HttpProblemException(StatusCodes.Status400BadRequest, "Attachment too large", "Upload attachment file should not be more than 25 MB.");
        }

        await using var stream = file.OpenReadStream();
        using var memoryStream = new MemoryStream();
        await stream.CopyToAsync(memoryStream, cancellationToken);
        var attachment = await carService.AddAttachmentAsync(id, file.FileName, file.ContentType, memoryStream.ToArray(), cancellationToken);
        return Results.Ok(attachment);
    })
    .DisableAntiforgery()
    .Accepts<IFormFile>("multipart/form-data")
    .WithName("UploadAttachment")
    .Produces<CarAttachmentResponse>()
    .ProducesProblem(StatusCodes.Status400BadRequest)
    .ProducesProblem(StatusCodes.Status403Forbidden)
    .ProducesProblem(StatusCodes.Status404NotFound)
    .ProducesProblem(StatusCodes.Status409Conflict);

cars.MapGet("/{id:guid}/attachments/{attachmentId:guid}", async (Guid id, Guid attachmentId, CarService carService, CancellationToken cancellationToken) =>
    {
        var result = await carService.DownloadAttachmentAsync(id, attachmentId, cancellationToken);
        return Results.File(result.Content, result.Attachment.ContentType, result.Attachment.FileName);
    })
    .WithName("DownloadAttachment")
    .Produces(StatusCodes.Status200OK)
    .ProducesProblem(StatusCodes.Status404NotFound);

cars.MapDelete("/{id:guid}/attachments/{attachmentId:guid}", async (Guid id, Guid attachmentId, CarService carService, CancellationToken cancellationToken) =>
        Results.Ok(await carService.RemoveAttachmentAsync(id, attachmentId, cancellationToken)))
    .WithName("DeleteAttachment")
    .Produces<CarAttachmentResponse>()
    .ProducesProblem(StatusCodes.Status403Forbidden)
    .ProducesProblem(StatusCodes.Status404NotFound)
    .ProducesProblem(StatusCodes.Status409Conflict);

await using (var scope = app.Services.CreateAsyncScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<CarDbContext>();
    var passwordService = scope.ServiceProvider.GetRequiredService<PasswordService>();
    await DbSeeder.SeedAsync(dbContext, passwordService);
}

app.Run();

public partial class Program;
