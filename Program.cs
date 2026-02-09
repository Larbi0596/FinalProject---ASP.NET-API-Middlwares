using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();



// Global exception handler
app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/json";

        await context.Response.WriteAsJsonAsync(new
        {
            Message = "An unexpected error occurred while processing your request."
        });
    });
});
//From STEP 2 - error handeling 

app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (Exception)
    {
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/json";

        await context.Response.WriteAsJsonAsync(new
        {
            error = "Internal server error."
        });
    }
});

//From STEP 3 - Authorization Middlware 

app.Use(async (context, next) =>
{
    var token = context.Request.Headers["Authorization"].FirstOrDefault();

    if (string.IsNullOrWhiteSpace(token) || token != "Bearer VALID_TOKEN")
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(new
        {
            error = "Unauthorized. Missing or invalid token."
        });
        return;
    }

    await next();
});


// Handle bad request / invalid JSON
app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (BadHttpRequestException ex)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsJsonAsync(new
        {
            Message = "Invalid request body.",
            Detail = ex.Message
        });
    }
});

// From STEP 1 - Logging middleware: logs method, path, and response status code
app.Use(async (context, next) =>
{
    var method = context.Request.Method;
    var path = context.Request.Path;

    await next();

    var statusCode = context.Response.StatusCode;
    Console.WriteLine($"[{DateTime.UtcNow:O}] {method} {path} -> {statusCode}");
});

// In‑memory user list with two initial users
var users = new List<User>
{
    new User { Id = 1, Username = "alice", UserAge = 25 },
    new User { Id = 2, Username = "bob", UserAge = 32 }
};

// CREATE with validation
app.MapPost("/users", (User user) =>
{
    try
    {
        if (string.IsNullOrWhiteSpace(user.Username))
            return Results.BadRequest(new { Message = "Username is required." });

        if (user.UserAge <= 0)
            return Results.BadRequest(new { Message = "UserAge must be a positive number." });

        if (users.Any(u => u.Username.Equals(user.Username, StringComparison.OrdinalIgnoreCase)))
            return Results.Conflict(new { Message = "A user with this username already exists." });

        var newId = users.Count == 0 ? 1 : users[^1].Id + 1;
        user.Id = newId;

        users.Add(user);
        return Results.Created($"/users/{newId}", user);
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message);
    }
});

// READ ALL
app.MapGet("/users", () =>
{
    try
    {
        return Results.Ok(users);
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message);
    }
});

// READ ONE BY ID
app.MapGet("/users/{id:int}", (int id) =>
{
    try
    {
        var user = users.FirstOrDefault(u => u.Id == id);
        return user is null
            ? Results.NotFound(new { Message = $"User with ID {id} was not found." })
            : Results.Ok(user);
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message);
    }
});

// UPDATE BY ID with validation
app.MapPut("/users/{id:int}", (int id, User updated) =>
{
    try
    {
        var index = users.FindIndex(u => u.Id == id);
        if (index == -1)
            return Results.NotFound(new { Message = $"User with ID {id} was not found." });

        if (string.IsNullOrWhiteSpace(updated.Username))
            return Results.BadRequest(new { Message = "Username is required." });

        if (updated.UserAge <= 0)
            return Results.BadRequest(new { Message = "UserAge must be a positive number." });

        if (users.Any(u => u.Id != id &&
                           u.Username.Equals(updated.Username, StringComparison.OrdinalIgnoreCase)))
            return Results.Conflict(new { Message = "Another user already has this username." });

        updated.Id = id;
        users[index] = updated;

        return Results.Ok(updated);
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message);
    }
});

// DELETE BY ID
app.MapDelete("/users/{id:int}", (int id) =>
{
    try
    {
        var removed = users.RemoveAll(u => u.Id == id);

        return removed == 0
            ? Results.NotFound(new { Message = $"User with ID {id} does not exist." })
            : Results.Ok(new { Message = $"User with ID {id} was deleted." });
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message);
    }
});

app.Run();

public class User
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public int UserAge { get; set; }
}
