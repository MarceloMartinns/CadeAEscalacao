# Cadê a escalação?

Gerencia campeonatos esportivos (futebol 11, futebol 7, futsal, vôlei e basquete): a lista e a
escalação da pelada, a classificação individual, campeonatos por equipe e amistosos.

```
api/   API em ASP.NET Core (.NET 10)
  src/CadeAEscalacao.Domain           entidades e regras, sem dependências
  src/CadeAEscalacao.Application      casos de uso e permissões
  src/CadeAEscalacao.Infrastructure   EF Core e PostgreSQL (schema "app")
  src/CadeAEscalacao.Api              endpoints, login e erros
  tests/                              testes do domínio e da API
  tools/CadeAEscalacao.Importer       importa planilhas antigas
web/   telas em React e TypeScript com o Tessera
```

## Rodar

A API e o front rodam juntos, cada um no seu terminal.

```powershell
cd api; dotnet run --project src/CadeAEscalacao.Api
```

```powershell
cd web; pnpm install; pnpm dev
```

Abra http://localhost:5173. O front repassa `/api` para a API, em http://localhost:5144.

Testes (pare a API antes; ela trava os arquivos do build):

```powershell
cd api; dotnet test
```

## Configurar

Segredos ficam nos User Secrets da API, nunca no repositório. Rode dentro de `api/src/CadeAEscalacao.Api`:

| Chave | Para quê |
| --- | --- |
| `ConnectionStrings:Default` | Banco PostgreSQL (obrigatória) |
| `Supabase:Url` e `Supabase:SecretKey` | Escudos e fotos no Supabase Storage. Sem elas, o resto funciona e só o envio de imagem é recusado. Para salvar a chave sem mostrá-la, use `salvar-chave.ps1` |
| `Google:ClientId` e `Google:ClientSecret` | Login com o Google. Sem elas, o botão não aparece |
| `Privacy:Controller` | Nome de quem responde pelo sistema, mostrado na política de privacidade. Preencha antes de publicar |
| `Privacy:Contact` | Contato opcional na política de privacidade |
| `Admin:Email` | E-mail da conta que administra o sistema: analisa todas as fotos e escudos denunciados. Crie essa conta antes de divulgar o site, porque o e-mail do cadastro não é confirmado |
| `SiteUrl` | Endereço do site nos e-mails. Padrão: `http://localhost:5173` |

```powershell
dotnet user-secrets set "Google:ClientId" "valor"
```

Para o Google, crie um ID do cliente OAuth do tipo "Aplicativo da Web" no Google Cloud e cadastre
o endereço de retorno `http://localhost:5173/api/auth/google/signin`.

Em desenvolvimento, o e-mail de redefinição de senha não é enviado: o link aparece no terminal da API.

## Banco

Depois de mudar uma entidade, dentro de `api/`:

```powershell
dotnet ef migrations add NomeDaMudanca --project src/CadeAEscalacao.Infrastructure --startup-project src/CadeAEscalacao.Api --output-dir Persistence/Migrations
```

```powershell
dotnet ef database update --project src/CadeAEscalacao.Infrastructure --startup-project src/CadeAEscalacao.Api
```

## Importar planilhas

Cada planilha tem um arquivo JSON de configuração em `Clubes/`, pasta que fica fora do git por ter
dados pessoais. Sem `--gravar`, o programa só confere a classificação com a da planilha.

```powershell
dotnet run --project tools/CadeAEscalacao.Importer -- ../Clubes/importacao-domingo.json
```

```powershell
dotnet run --project tools/CadeAEscalacao.Importer -- ../Clubes/importacao-domingo.json --gravar presidente@exemplo.com
```

A conta do presidente precisa existir e estar com o cadastro completo antes de gravar. Para ligar
outras pessoas que já têm conta, use `"memberAccounts": { "Nome": "email@exemplo.com" }` na configuração.
