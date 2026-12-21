# CLAUDE.md

Projeto full stack: **back-end em C# (ASP.NET Core)** e **front-end em React + TypeScript com o
framework de UI Tessera**. Converse comigo em português.

## Estrutura

```
api/   → ASP.NET Core Web API (.NET): regras de negócio, banco, autenticação
web/   → React 19 + Vite + TypeScript, telas feitas com o Tessera
```

- O front fala com a API só por HTTP/JSON. Contratos (DTOs) definidos na API e espelhados em
  tipos TypeScript em `web/src/api/`.
- Nada de Blazor ou Razor para telas: a UI é toda no `web/` com o Tessera.

## Tessera (front-end)

O Tessera é um framework de UI meu, sobre MUI 9 + Emotion. Fica em `C:\Labs\tessera` e é
instalado por link local (não está no npm):

```json
"@tessera-ts/assets": "link:../../tessera/packages/assets",
"@tessera-ts/templates": "link:../../tessera/packages/templates"
```

Peer dependencies que o `web/` precisa ter: `react` e `react-dom` 19, `@mui/material` 9,
`@emotion/react` e `@emotion/styled` 11. Date pickers, gráficos e a fonte Inter já vêm com o assets.

### Pacotes

- **`@tessera-ts/assets`**: componentes (TextField, Select, Autocomplete, DatePicker, Button,
  Table, Modal, Drawer, Tabs, Chart, Calendar...). Use estes no lugar dos componentes do MUI.
- **`@tessera-ts/templates`**: moléculas, organismos e páginas prontas (AppLayout,
  DashboardShell, DashboardTemplate, TablesTemplate, FormTemplate, LoginTemplate, WizardTemplate,
  KanbanTemplate, ChatTemplate, ProfileTemplate...). Comece cada tela por um template.
- **`@tessera-ts/services`**: validadores e formatadores em TS puro. Só para validar na tela;
  a validação que vale é a da API em C#.

### Como usar

- Um `TesseraProvider` na raiz do app, com `theme` (de `createTesseraTheme`) e `defaults`
  (`ComponentDefaults`), definidos num arquivo próprio, por exemplo `web/src/theme/tessera.ts`.
- Ordem de prioridade do visual: **tema < `defaults` do provider < props da instância**.
  O visual comum vai nos `defaults`; prop na instância só quando aquela tela for diferente.
- Monte telas com templates e assets. Não recrie com MUI cru algo que o Tessera já tenha.

### Onde consultar

- Código e tipos das props: `C:\Labs\tessera\packages\assets\src\components\<Nome>\` e
  `C:\Labs\tessera\packages\templates\src\{molecules,organisms,templates}\<Nome>\`.
- Exemplos: os arquivos `*.stories.tsx` de cada componente e o `Introducao.mdx` de cada pacote.
- Uso real: o projeto `C:\Labs\tessera_matriz` (vitrine e 10 sistemas de exemplo).
  Ex.: `src/systems/futebol/tessera.defaults.ts` mostra tema e `defaults`.
- Leia os tipos (`*.types.ts`) antes de usar um componente; não chute props.

### Regras

- **Não altere o Tessera a partir deste projeto.** Se faltar algo nele (componente, prop, bug),
  pare e me avise. A mudança é feita no repositório do Tessera e depois rodo
  `pnpm build` em `C:\Labs\tessera` para atualizar o `dist`.
- Depois de um rebuild do Tessera, se o Vite mostrar "arquivo não encontrado" no `dist`,
  recarregue a página.

## Back-end (C#)

- .NET atual, ASP.NET Core Web API com controllers ou minimal APIs, injeção de dependência e
  `async` em todo I/O.
- Camadas simples: Api (endpoints) → Application (casos de uso, validação com FluentValidation)
  → Domain (entidades e regras) → Infrastructure (EF Core, serviços externos).
- Erros no formato ProblemDetails; o front mostra a mensagem com os componentes de feedback do
  Tessera (Alert, AlertBanner).
- Testes com xUnit.

## Testes

- Toda função nova e todo ajuste em funcionalidade existente vêm com teste, no back, no front ou
  nos dois, conforme o que a mudança afeta. Avalie caso a caso; se não precisar de teste, diga o motivo.
- Correção de bug vem com um teste que falha sem a correção.
- Back: xUnit em `api/tests/` (regras em Domain.Tests, fluxos e permissões em Api.Tests).
- Front: Vitest e Testing Library, em `*.test.ts(x)` ao lado do código. A API falsa e os dados
  fictícios ficam em `web/src/test/`.
- Rode os testes afetados antes de dar a tarefa como pronta.

## Convenções

- Identificadores de código em inglês; comentários, JSDoc e XML docs em português.
- Acessibilidade WCAG AA: contraste, rótulos nos campos, navegação por teclado.
- Nomes de exemplo fictícios; sem logotipos de marcas reais.
- Refatorar sem medo nesta fase inicial; sem código de compatibilidade.
- Commit e push só quando eu pedir.

## Comandos

```powershell
# front
cd web; pnpm dev
cd web; pnpm build
cd web; pnpm test
# back
cd api; dotnet run
cd api; dotnet test
```
