# C Larp

C Larp é uma linguagem experimental compilada para programas de terminal e
ferramentas de sistemas. O compilador suporta Windows x64 e Linux x86_64.

Este repositório contém o compilador bootstrap, escrito em C#/.NET, o terminal
do compilador e os testes. Os backends próprios geram programas C Larp PE32+
no Windows e ELF64 no Linux; os programas produzidos não usam o runtime .NET.

O bootstrap executável liga os módulos próprios em uma única montagem para
formar uma distribuição portátil e autocontida em cada sistema.

## Estado

Implementação dos Blocos 1 a 8 concluída:

- fundação compilável, terminal inicial e comandos básicos;
- corpus oficial com 51 programas C Larp;
- 22 casos aceitos com resultados esperados;
- 29 casos rejeitados cobrindo todas as fases atuais;
- catálogo estável de diagnósticos e validador estrutural;
- lexer real com tokens, valores, spans, linha, coluna e recuperação de erros;
- diagnósticos léxicos `L0001` a `L0005`;
- inspeção por `clarp emit tokens` e regressão por `clarp corpus lex`;
- parser com AST tipada, precedência e recuperação sintática;
- diagnósticos `P1001` a `P1006` e fallback seguro `P1099`;
- inspeção por `clarp emit ast` e regressão por `clarp corpus parse`;
- símbolos, escopos, tipos e inicialização definida;
- verificação de retorno, laços, módulos e assinaturas;
- comando real `clarp check` e regressão `clarp corpus semantic`;
- IR tipada com funções, slots, temporários e blocos básicos;
- lowering de condicionais, laços, curto-circuito, chamadas e retornos;
- verificador estrutural e de tipos da IR;
- inspeção por `clarp emit typed-ir` e regressão por `clarp corpus ir`;
- emissor próprio de instruções AMD64 e ABI x64 do Windows;
- escritor próprio de PE32+ com imports, unwind e relocations;
- runtime mínimo nativo para as sete funções de `std.io`;
- verificador estrutural PE e emissão byte a byte determinística;
- emissor Linux x86_64 com ABI System V AMD64;
- escritor próprio de ELF64 estático, sem `clang`, `ld`, libc ou carregador
  dinâmico;
- runtime Linux por syscalls, segmentos RX/R separados e pilha não executável;
- seleção automática do backend nativo conforme o sistema hospedeiro;
- geração por `clarp build` e regressão por `clarp corpus backend`;
- execução integrada por `clarp run`, preservando streams e exit code;
- timeout, limite de saída e limpeza segura de temporários;
- terminal com todos os sete atalhos obrigatórios ativos;
- validação ponta a ponta dos 51 casos oficiais;
- distribuições portáteis e autocontidas para Windows x64, Linux x64 com glibc
  e Linux x64 com musl.

Versão atual: `C Larp Compiler 0.1.0-alpha.10`. O alvo mostrado por `--version`
é escolhido automaticamente entre `windows-x64` e `linux-x64`.

A Alpha 9 acrescentou um editor de código ao próprio terminal. A Alpha 10
mantém esse editor e acrescenta entrada interativa aos programas compilados
com `io::read_line()`, `io::read_i32()` e `io::read_bool()`. Os programas
escritos para as versões anteriores continuam compatíveis.

## Usar a distribuição portátil

Os pacotes finais incluem o runtime necessário no próprio executável; não é
preciso instalar .NET.

No Windows 10 ou 11 x64, depois de extrair o ZIP:

```powershell
.\clarp.exe --version
.\clarp.exe
.\clarp.exe check .\examples\hello.clarp
.\clarp.exe build .\examples\hello.clarp -o .\hello.exe
.\hello.exe
.\clarp.exe run .\examples\hello.clarp
```

Ao executar `clarp.exe` sem argumentos, use `new meu_programa.clarp` para
começar um arquivo dentro do terminal. Consulte `docs/QUICKSTART_ALPHA_10.md`
ou `LEIA-ME.md` dentro do pacote para o tutorial completo.

No Linux x86_64, escolha o pacote `LINUX_X64` para distribuições com glibc
(incluindo CachyOS, antiX, Arch, Debian, Ubuntu e Fedora) ou
`LINUX_MUSL_X64` para distribuições com musl, como Alpine. Depois de extrair o
arquivo `.tar.gz`:

```bash
./clarp --version
./clarp
./clarp check examples/hello.clarp
./clarp build examples/hello.clarp -o hello
./hello
./clarp run examples/hello.clarp
```

O pacote já registra `clarp` como executável. Se a ferramenta de extração não
preservar a permissão, execute `chmod +x clarp`. O guia específico está em
`docs/QUICKSTART_LINUX_X64_ALPHA_10.md`.

O suporte Linux atual é x86_64/AMD64. ARM64 e sistemas Linux de 32 bits exigem
backends e pacotes próprios.

## Entrada interativa da Alpha 10

O módulo `std.io` possui sete funções. As quatro operações de saída permanecem
iguais, e as três novas leituras não recebem argumentos:

```clarp
get str as nome = io::read_line();
get i32 as idade = io::read_i32();
get bool as continuar = io::read_bool();
```

Cada chamada lê uma linha de `stdin`, com limite de 4096 bytes. `read_line`
remove o terminador e retorna string vazia em EOF. `read_i32` aceita espaços
externos e sinal e retorna `0` para entrada inválida ou overflow. `read_bool`
aceita exatamente `true` ou `false` minúsculos, com espaços externos, e
retorna `false` para qualquer entrada inválida. Veja
`docs/INPUT_SPEC_ALPHA_10.md` e `examples/entrada.clarp`.

## Requisitos para desenvolver o bootstrap

- Windows x64 ou Linux x86_64;
- .NET SDK 10.0.300;
- PowerShell 7/Windows PowerShell 5.1 para os scripts `.ps1`, ou Bash para o
  script de publicação Linux.

## Compilar

```powershell
dotnet build CLarp.slnx -c Release
```

## Testar

```powershell
dotnet run --project tests/CLarp.SmokeTests -c Release
dotnet run --project tests/CLarp.LinuxBackendTests -c Release
dotnet run --project tests/CLarp.WindowsInputBackendTests -c Release
```

No Windows, o fluxo interativo completo do editor pode ser exercitado em um
pseudoterminal real depois do build:

```powershell
dotnet run --project tools/CLarp.TerminalHarness -c Release -- `
    src/CLarp.Cli/bin/Release/net10.0/clarp.exe --timeout 30
```

## Executar

```powershell
dotnet run --project src/CLarp.Cli -- --version
dotnet run --project src/CLarp.Cli -- --help
dotnet run --project src/CLarp.Cli -- doctor
dotnet run --project src/CLarp.Cli -- corpus validate corpus
dotnet run --project src/CLarp.Cli -- corpus lex corpus
dotnet run --project src/CLarp.Cli -- corpus parse corpus
dotnet run --project src/CLarp.Cli -- corpus semantic corpus
dotnet run --project src/CLarp.Cli -- corpus ir corpus
dotnet run --project src/CLarp.Cli -- corpus backend corpus
dotnet run --project src/CLarp.Cli -- check examples/hello.clarp
dotnet run --project src/CLarp.Cli -- emit tokens examples/hello.clarp
dotnet run --project src/CLarp.Cli -- emit ast examples/hello.clarp
dotnet run --project src/CLarp.Cli -- emit typed-ir examples/hello.clarp
dotnet run --project src/CLarp.Cli -- build examples/hello.clarp -o hello
dotnet run --project src/CLarp.Cli -- run examples/hello.clarp
```

Sem argumentos, o executável abre o terminal inicial do compilador.
Sem `-o`, `build` usa `.exe` no Windows e nenhum sufixo no Linux.

## Validar o corpus

```powershell
powershell.exe -ExecutionPolicy Bypass -File scripts/validate-corpus.ps1
```

O comando confere manifesto, arquivos, codificação, caminhos, oráculos de
execução e cobertura do catálogo de diagnósticos. Ele não interpreta nem
compila os programas.

## Validar o lexer

```powershell
powershell.exe -ExecutionPolicy Bypass -File scripts/validate-lexer.ps1
```

Esse comando executa o lexer sobre os 51 programas e exige que os cinco casos
léxicos inválidos produzam exatamente o código e a localização esperados.

## Validar o parser

```powershell
powershell.exe -ExecutionPolicy Bypass -File scripts/validate-parser.ps1
```

O parser é executado sobre todos os casos que passam pelo lexer. As sete
rejeições sintáticas precisam produzir código e localização exatos.

## Validar a semântica

```powershell
powershell.exe -ExecutionPolicy Bypass -File scripts/validate-semantics.ps1
```

Os 12 casos inválidos de lexer/parser são interrompidos antes da análise. Os
22 programas aceitos precisam passar, e 17 precisam produzir exatamente o
diagnóstico semântico previsto.

## Validar a IR tipada

```powershell
powershell.exe -ExecutionPolicy Bypass -File scripts/validate-ir.ps1
```

Os 22 programas aceitos precisam produzir IR verificada e determinística. Os
29 rejeitados param antes do lowering.

## Validar o backend nativo

```powershell
powershell.exe -ExecutionPolicy Bypass -File scripts/validate-backend.ps1
```

Os 22 programas aceitos precisam produzir PE32+ válido e determinístico. O
backend é executado duas vezes sobre cada fonte e os bytes são comparados.
No Linux, a suíte `CLarp.LinuxBackendTests` exige ELF64 AMD64 estático e
determinístico, valida a ABI System V, as permissões dos segmentos e executa
todo o corpus aceito em um emulador de CPU.

Para também iniciar os programas no Windows:

```powershell
powershell.exe -ExecutionPolicy Bypass -File scripts/validate-native-runtime.ps1
```

Uma política local de Integridade de Código pode bloquear executáveis sem
assinatura. O script separa esse bloqueio externo de uma divergência real.

## Validar o fluxo ponta a ponta

```powershell
powershell.exe -ExecutionPolicy Bypass -File scripts/validate-end-to-end.ps1
```

Esse script usa o comando público `run` nos 51 programas, compara exatamente
stdout, stderr e exit code, confirma as rejeições e procura temporários
vazados. Ele também executa uma fonte em caminho com espaços e símbolos e
confirma que um `.exe` persistente vizinho permanece intacto.

## Terminal interativo

Sem argumentos, `clarp` abre o terminal com dois modos:

- **modo de comandos**, usado para escolher ações e arquivos;
- **modo de edição**, usado para escrever o código C Larp no próprio terminal.

Os comandos do editor são:

| Comando | Ação |
|---|---|
| `new [arquivo.clarp]` | inicia um buffer com modelo básico e entra no editor |
| `open [arquivo.clarp]` | abre um arquivo existente e entra no editor |
| `edit` | volta ao editor com o buffer atual |
| `save [novo.clarp]` | salva em UTF-8 ou escolhe um novo caminho |
| `close` | fecha o buffer atual, com proteção se houver alterações |
| `larpfetch [tema]` | mostra logo/especificações e troca as cores da sessão |

Os comandos já existentes continuam disponíveis: `check`, `build`, `run`,
`status`, `clear`, `help` e `quit`.

| Tecla | Ação | Modo |
|---|---|---|
| `Ctrl+N` | novo arquivo | comandos |
| `Ctrl+O` | abrir arquivo | comandos |
| `Ctrl+E` | entrar ou voltar ao editor | comandos |
| `Ctrl+S` | salvar | ambos |
| `F6` | verificar diretamente o conteúdo atual do buffer | ambos |
| `F7` | salvar e compilar | ambos |
| `F5` | salvar, compilar e executar | ambos |
| `F8` ou `Esc` | voltar aos comandos sem perder o buffer | editor |
| `F1` | ajuda | ambos |
| `Ctrl+L` | limpar ou redesenhar a tela | comandos |
| `Ctrl+Q` | sair com proteção de alterações | ambos |

O editor mantém um único buffer e mostra linhas, cursor, arquivo atual e estado
de alteração. Operações que substituem ou fecham um buffer alterado não o
descartam silenciosamente. Se o arquivo mudar fora do compilador, o editor
recusa a sobrescrita; `save outro.clarp` preserva o buffer em um novo caminho.

### Larpfetch e temas

`larpfetch` mostra uma logo hexagonal em caracteres e informações reais da
versão, linguagem, alvo nativo, sistema, arquitetura, CPU lógica, runtime,
biblioteca disponível, terminal, documento e tema atual.

```text
larpfetch
larpfetch temas
larpfetch roxo
```

Temas disponíveis: `padrao`, `roxo`, `azul`, `verde`, `ambar`, `vermelho` e
`mono`. A alteração vale para a sessão atual do C Larp e não modifica o
fundo nem a configuração global do terminal.

A Alpha 10 ainda não possui depurador, autocomplete, múltiplas abas ou realce
semântico de sintaxe.

## Publicação

Os scripts da Alpha 10 publicam e empacotam a edição Windows sem substituir
artefatos da Alpha 9:

```powershell
powershell.exe -ExecutionPolicy Bypass -File scripts/publish-alpha-10.ps1
powershell.exe -ExecutionPolicy Bypass -File scripts/package-alpha-10.ps1
```

O publish gera um único `clarp.exe` autocontido; o pacote reúne o executável,
seis exemplos, o corpus e a documentação. Os scripts
`publish-alpha-9.ps1`, `package-alpha-9.ps1`,
`audit-package-alpha-9.ps1` e `release-alpha-9.ps1` permanecem no
repositório para reproduzir e auditar a edição anterior.

Os scripts do Bloco 8 continuam no repositório como registro histórico, mas a
reprodução exata da Alpha 8 depende da árvore-fonte original; os artefatos
Alpha 8 já auditados permanecem preservados em `outputs`.

Para Linux, `scripts/publish-alpha-10-linux-x64.ps1` e
`scripts/package-alpha-10-linux-x64.ps1` geram os pacotes glibc ou musl a
partir de qualquer máquina com o SDK .NET:

```powershell
powershell.exe -ExecutionPolicy Bypass `
    -File scripts/publish-alpha-10-linux-x64.ps1
powershell.exe -ExecutionPolicy Bypass `
    -File scripts/package-alpha-10-linux-x64.ps1
```

Os executáveis C Larp gerados no Linux são ELF64 estáticos por syscalls e não
dependem da libc da distribuição.

## Arquitetura

```text
arquivo .clarp
    -> lexer
    -> parser / AST
    -> resolução e tipos
    -> IR tipada
    -> seleção do alvo hospedeiro
       -> backend Windows x64 / ABI Microsoft -> executável PE/COFF
       -> backend Linux x86_64 / ABI System V -> executável ELF64 estático
```

Os contratos aprovados estão em `docs/SCOPE_V0.1.md`. As especificações ficam
em `docs/LEXICAL_SPEC_V0.1.md`, `docs/SYNTAX_SPEC_V0.1.md` e
`docs/SEMANTIC_SPEC_V0.1.md`. O contrato da IR está em
`docs/TYPED_IR_SPEC_V0.1.md` e o backend em
`docs/NATIVE_BACKEND_SPEC_V0.1.md`. O runner e o terminal estão em
`docs/EXECUTION_SPEC_V0.1.md`; o contrato detalhado da entrada está em
`docs/INPUT_SPEC_ALPHA_10.md`. O formato do corpus está em `corpus/README.md`,
os erros em `docs/DIAGNOSTICS_V0.1.md` e o progresso em `docs/STATUS.md`.
