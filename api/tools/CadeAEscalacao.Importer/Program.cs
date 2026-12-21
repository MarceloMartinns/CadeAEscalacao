using System.Text.Json;
using System.Text.Json.Serialization;
using CadeAEscalacao.Domain.People;
using CadeAEscalacao.Importer;
using CadeAEscalacao.Infrastructure;
using CadeAEscalacao.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

// Importa a temporada de um clube a partir das planilhas (CSV).
//   dotnet run --project tools/CadeAEscalacao.Importer -- <config.json>                      → só confere
//   dotnet run --project tools/CadeAEscalacao.Importer -- <config.json> --gravar <e-mail>    → grava no banco
// O e-mail é o da conta que será presidente do clube; ela precisa existir, com o cadastro completo.
if (args is not ([_] or [_, "--gravar", _]))
{
    Console.Error.WriteLine("Uso: <config.json> [--gravar <e-mail do presidente>]");
    return 1;
}

var json = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
var configPath = Path.GetFullPath(args[0]);
var config = JsonSerializer.Deserialize<ImportConfig>(File.ReadAllText(configPath), json)!;
var sheet = SheetReader.Read(config, Path.GetDirectoryName(configPath)!);

if (args.Length == 1)
{
    ImportPlan.Build(config, sheet, new Dictionary<string, Person>()).Print(sheet);
    Console.WriteLine("\nNada foi gravado. Use --gravar <e-mail do presidente> para importar.");
    return 0;
}

var connectionString = new ConfigurationBuilder().AddUserSecrets<Program>().AddEnvironmentVariables().Build().GetConnectionString("Default")
    ?? throw new InvalidOperationException("Configure ConnectionStrings:Default nos User Secrets.");
await using var services = new ServiceCollection().AddInfrastructure(connectionString).BuildServiceProvider();
await using var scope = services.CreateAsyncScope();
var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

var accounts = new Dictionary<string, Person>();
foreach (var (name, address) in (config.MemberAccounts ?? []).Append(new(config.PresidentName, args[2])))
{
    var email = address.Trim().ToUpperInvariant();
    var person = await db.People.FirstOrDefaultAsync(p => db.Users.Any(u => u.Id == p.UserId && u.NormalizedEmail == email));
    if (person is null)
    {
        Console.Error.WriteLine($"{name}: não há conta com cadastro completo para o e-mail informado. Crie a conta no sistema e tente de novo.");
        return 1;
    }

    accounts[name] = person;
}

if (await db.Clubs.AnyAsync(c => c.Name == config.Club))
{
    Console.Error.WriteLine($"O clube {config.Club} já existe no banco. Nada foi gravado.");
    return 1;
}

var plan = ImportPlan.Build(config, sheet, accounts);
plan.Print(sheet);
db.People.AddRange(plan.NewPeople);
db.Clubs.Add(plan.Club);
db.Championships.Add(plan.Championship);
db.GameDays.AddRange(plan.GameDays);
await db.SaveChangesAsync();
Console.WriteLine($"\nGravado: {plan.NewPeople.Count} pessoas sem conta e {plan.GameDays.Count} jogos.");
return 0;
