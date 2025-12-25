using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Http;

var builder = WebApplication.CreateBuilder(args);

var jwtKey = Encoding.UTF8.GetBytes("SUPER_SECRET_JWT_KEY_1234567890123456");

builder.Services.AddTransient<DBManager>();

builder.Services.AddCors(o =>
    o.AddPolicy("all", p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod())
);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.RequireHttpsMetadata = false;
        o.SaveToken = true;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(jwtKey),
            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddAuthorization();

var app = builder.Build();

var db = app.Services.GetRequiredService<DBManager>();
db.InitializeDatabase();

app.UseCors("all");
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapPost("/login", (UserDto u, DBManager db) =>
{
    var id = db.AuthenticateUser(u.Username, u.Password);
    if (id == null) return Results.BadRequest();

    var claims = new[]
    {
        new Claim("id", id.Value.ToString()),
        new Claim("username", u.Username)
    };

    var token = new JwtSecurityToken(
        claims: claims,
        expires: DateTime.UtcNow.AddHours(2),
        signingCredentials: new SigningCredentials(
            new SymmetricSecurityKey(jwtKey),
            SecurityAlgorithms.HmacSha256
        )
    );

    return Results.Ok(new { token = new JwtSecurityTokenHandler().WriteToken(token) });
});
app.MapPost("/register", (UserDto u, DBManager db) =>
{
    var success = db.RegisterUser(u.Username, u.Password);
    return success ? Results.Ok() : Results.BadRequest("Пользователь с таким логином уже существует");
});

app.MapPost("/api/sort/gnome",
    (SortRequest r, ClaimsPrincipal user, DBManager db) =>
{
    var userId = int.Parse(user.FindFirst("id")!.Value);
    int[] numbers;

    if (!string.IsNullOrWhiteSpace(r.numbers))
        numbers = r.numbers.Split(',').Select(int.Parse).ToArray();
    else
        numbers = Enumerable.Range(0, r.randomSize).Select(_ => Random.Shared.Next(100)).ToArray();

    var original = numbers.ToArray();
    GnomeSort(numbers);

    db.SaveSortHistory(userId,
        string.Join(",", original),
        string.Join(",", numbers),
        0
    );

    return Results.Ok(numbers);
}).RequireAuthorization();


app.MapGet("/api/history", (ClaimsPrincipal user, DBManager db) =>
{
    var userId = int.Parse(user.FindFirst("id")!.Value);
    var history = db.GetSortHistory(userId)
        .Select(h => new { Input = h.Input, Result = h.Result, Time = h.Time });
    return Results.Json(history, new System.Text.Json.JsonSerializerOptions
    {
        PropertyNamingPolicy = null
    });
}).RequireAuthorization();



app.MapDelete("/api/history/delete", (ClaimsPrincipal user, DBManager db) =>
{
    var userId = int.Parse(user.FindFirst("id")!.Value);
    db.DeleteSortHistory(userId);
    return Results.Ok();
}).RequireAuthorization();

app.MapPost("/api/change-password", (ChangePasswordRequest req, ClaimsPrincipal user, DBManager db) =>
{
    var userId = int.Parse(user.FindFirst("id")!.Value);

    var success = db.ChangePassword(userId, req.NewPassword);

    return success ? Results.Ok() : Results.BadRequest("Не удалось изменить пароль");
}).RequireAuthorization();



app.Run();

static void GnomeSort(int[] a)
{
    int i = 0;
    while (i < a.Length)
        if (i == 0 || a[i] >= a[i - 1]) i++;
        else (a[i], a[i - 1]) = (a[i - 1], a[i--]);
}

record UserDto(string Username, string Password);
record SortRequest(string numbers, int randomSize);
record ChangePasswordRequest(string NewPassword);