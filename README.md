# Reserva de Equipamentos de Makerspace

Em parques tecnológicos como o Itec Park, onde trabalhei como bolsista, a cortadora a laser, as impressoras 3D e o scanner 3D ficam ocupados o dia inteiro. Com o controle em planilha, as reservas conflitam (há mais de uma máquina do mesmo tipo e ninguém sabe qual foi marcada), gente sem treinamento usa as máquinas e a manutenção não bloqueia a agenda.

Este projeto é uma API de reservas com regras claras e testadas (.NET 10, ASP.NET Core, EF Core e PostgreSQL), com uma interface em Blazor WebAssembly para quem reserva (login, agenda semanal, reservar e cancelar) e para a Equipe e a Coordenação do parque.

**Demonstração:** <https://reserva-makerspace.pages.dev>. Na tela de entrada, um clique entra como Ana (Usuário), Beto (Equipe) ou Carla (Coordenação), sem senha. A API fica num plano gratuito que dorme depois de 15 minutos sem uso: a primeira visita espera uns 30 segundos, com o aviso "Acordando o servidor". Os dados voltam ao início cada vez que o servidor acorda.

## Estado

Roteiro em `docs/specs/2026-11-24-c1-reserva-makerspace-design.md` (§9).

- **1.1 Esqueleto: concluído.** Solução, `Intervalo` (primeira regra do domínio), PostgreSQL com a primeira migração, `/saude`, erros em ProblemDetails, OpenAPI com Scalar, Docker, Compose e CI.
- **1.2 Login e papéis: concluído.** Cadastro, login com JWT de 60 min, `/me`, papéis cumulativos (Usuário, Equipe e Coordenação), primeira Coordenação por variáveis de ambiente, e `GET /usuarios` e `PUT /usuarios/{id}/papel` para a Coordenação. Toda rota exige login, menos as públicas.
- **1.3 Tipos e máquinas: concluído.** `GET`, `POST` e `PUT` de tipos de equipamento e de máquinas (a Coordenação cadastra e altera; qualquer pessoa logada consulta, inclusive as máquinas inativas), com nome único sem diferenciar maiúsculas e minúsculas. No Compose e no ambiente de desenvolvimento, a API sobe com dados de exemplo do Itec Park (ADR 0004). O CI passou para as versões das actions que rodam no Node 24, e o Dockerfile usa o mesmo SDK do `global.json`.
- **1.4 Treinamentos: concluído.** A Equipe e a Coordenação registram e revogam treinamentos (pessoa por tipo de equipamento, válidos por 12 meses); renovar é registrar outro, e o histórico fica. Cada pessoa vê os seus em `GET /me/treinamentos`. A situação (válido, vencido ou revogado) é calculada pelo relógio da API, que vale também na validação do JWT (ADR 0005). Os dados de exemplo ganharam treinamentos.
- **1.5 Reservas, o núcleo: concluído.** Qualquer pessoa logada reserva uma máquina (`POST /reservas`) com as regras da §4.2 da spec: treinamento válido até o fim da reserva, sem sobreposição (mesmo com pedidos simultâneos), duração máxima do tipo, até 7 dias de antecedência e no máximo 2 reservas pessoais ativas. A Equipe e a Coordenação também fazem demandas do parque (até 30 dias, sem duração máxima). Cada pessoa vê e cancela as suas, e a Equipe lista as de todos. Revogar um treinamento cancela as reservas futuras da pessoa no tipo, e uma máquina com reservas futuras não é desativada. A concorrência está no ADR 0006.
- **1.6 Disponibilidade, agenda e desmarcação: concluído.** `GET /disponibilidade` lista as máquinas livres de um tipo num intervalo, e `GET /equipamentos/{id}/agenda` mostra as reservas de uma máquina numa janela de até 31 dias (o nome de quem reservou só aparece para a Equipe; o Usuário o vê nas reservas dele). A Equipe e a Coordenação podem desmarcar reservas pessoais para encaixar uma demanda do parque, com o campo `motivoDesmarcacao` do `POST /reservas` e as 4 travas da spec, na mesma transação da criação. Todo 409 de agenda traz também as máquinas livres. As decisões estão no ADR 0007.
- **1.7 Manutenção: concluído.** A Equipe e a Coordenação registram uma manutenção numa máquina (`POST /equipamentos/{id}/manutencoes`), que cancela toda reserva ativa que cruze o intervalo (`CanceladaPorManutencao`, inclusive a em andamento e as das duas finalidades) e bloqueia reservas novas. Uma manutenção não se sobrepõe a outra, e a Equipe pode encerrá-la antes do fim. A manutenção aparece na agenda (`manutencoes`), na consulta de máquinas livres, na regra de conflito do `POST /reservas` e na trava "manutenção não se desmarca". Com isso a API está completa. As decisões estão no ADR 0008.
- **1.8 Blazor, parte 1: concluído.** A interface em Blazor WebAssembly: login, agenda semanal por máquina com as reservas e as manutenções, reservar pela agenda (os 409 viram explicação: a manutenção que fecha o horário, a máquina livre com um botão e, para a Equipe, o motivo da desmarcação), minhas reservas e cancelar, no visual "Bancada". A API ganhou CORS e o campo `minha` na agenda. As decisões estão no ADR 0009.
- **1.9 Blazor, parte 2: concluído.** As telas da Equipe e da Coordenação. A Equipe vê todas as reservas (com filtros por máquina e por pessoa), registra e revoga treinamentos e registra e encerra manutenções, inclusive "parar a máquina agora". A Coordenação cadastra e altera tipos e máquinas e define o papel das pessoas, e os 409 da API viram explicação na tela. O menu e as páginas seguem o papel, e a API continua decidindo cada pedido (a Equipe passou a ler `GET /usuarios`). As decisões estão no ADR 0010.
- **1.10 Visual: concluído.** A direção "Bancada" ficou mais ousada, com as mesmas cores. O cabeçalho virou o tapete de corte, com uma régua, o selo do papel e as abas. A fonte IBM Plex fica hospedada no próprio Web. As telas ganharam conteúdo centralizado, listas em grade e telas vazias que orientam. O login tem duas metades, e entrou um painel inicial por papel, sem mudar a API. As decisões estão no ADR 0011.
- **1.11 Deploy gratuito: concluído.** O Web está no Cloudflare Pages, a API no Render e o banco no Neon, publicados por um job do CI depois dos testes, só na `main`. A tela de entrada ganhou três botões de demonstração, um por papel, sem senha. No modo demonstração, a API redefine os dados a cada subida e trava o papel dessas contas. O login, o cadastro e a demonstração ganharam um limite de tentativas por IP, e o Web avisa quando a API está acordando. As decisões estão nos ADRs 0012 e 0013.
- **1.12 Máquinas e itens, com dias disponíveis e papel mínimo: concluído na branch `feat/maquinas-e-itens`, aguardando o PR.** A Coordenação cadastra também itens (uma estação de solda), que se reservam por horário e podem dispensar o treinamento (o tipo ganhou "exige treinamento"). Em cada máquina ou item, ela define em que dias e em que horário aceita reserva e qual o papel mínimo de quem reserva. A regra da janela fica num objeto do domínio, que a criação da reserva e a consulta de máquinas livres usam, no fuso de São Paulo. O formulário de reserva mostra a janela e o papel antes do erro. As decisões estão no ADR 0014.

### Telas

![O painel inicial visto pelo Beto Bolsista, da Equipe: o cabeçalho verde com a régua e as abas, "Olá, Beto", as próximas reservas dele, os treinamentos válidos, "Hoje no parque" com uma reserva que atravessa a meia-noite e o quadro das máquinas, com 5 de 6 aceitando reservas](docs/imagens/painel-1.10.png)

A captura mostra o painel inicial visto pelo Beto Bolsista (Equipe): as próximas reservas dele, os treinamentos, "Hoje no parque" (uma reserva que atravessa a meia-noite) e quantas máquinas aceitam reservas. Os horários aparecem sempre no fuso de São Paulo, qualquer que seja o fuso do navegador.

![A tela Treinamentos vista pelo Beto Bolsista, da Equipe: a Ana Aluna escolhida no campo "Pessoa", o formulário "Registrar treinamento" e os treinamentos dela em grade, com a Cortadora a laser "Vencido", a Impressora 3D de resina "Revogado", com o motivo, e a Impressora 3D FDM "Válido"](docs/imagens/treinamentos-1.10.png)

A segunda captura mostra a tela de treinamentos vista pelo Beto Bolsista (Equipe): a Ana escolhida no campo "Pessoa", o formulário de registro e os treinamentos dela, com a Cortadora a laser vencida, a Impressora 3D de resina revogada (com o motivo) e a Impressora 3D FDM válida.

- **Login** (`/login`): em duas metades. O tapete diz o que o sistema faz, e o formulário pede e-mail e senha. O erro não diz qual dos dois está errado, e a tela avisa "Sua sessão expirou. Entre de novo." quando o token vence. A sessão fica no `sessionStorage` e acaba com a aba. Depois do login, a pessoa vai para o painel.
  - No link público aparece também o bloco "Demonstração, sem senha", com "Ana · Usuário", "Beto · Equipe" e "Carla · Coordenação". Como a sessão é por aba, dá para abrir um papel em cada aba.
  - Enquanto a API não responde, uma faixa diz "Acordando o servidor gratuito… pode levar até 2 minutos (N s)", e os botões mostram "Aguardando o servidor".
- **Início** (`/`): o painel. Todos veem as próximas reservas (até 3) e um treinamento por tipo, com "Vence em breve" quando faltam 30 dias ou menos. A Equipe e a Coordenação veem também "Hoje no parque" (as reservas que cruzam o dia de hoje) e quantas máquinas aceitam reservas. O Usuário nem faz os pedidos da Equipe, e cada quadro carrega e falha sozinho.
- **Agenda** (`/agenda`): a semana de segunda a domingo de uma máquina, com "Sua reserva", "Ocupada", "Demanda do parque" e "Manutenção" (com o motivo). A máquina e a semana ficam na URL, então o link é compartilhável. Clicar numa hora vazia preenche o formulário de reserva ao lado. No celular, um dia por vez. Ao escolher a máquina, uma linha de disponibilidade mostra só o que se aplica, como "Disponível seg–sex, 8h–18h · Equipe e Coordenação · Sem treinamento". Se o papel da pessoa não alcança a máquina, ela continua na lista e a agenda continua visível (como a máquina inativa), e um aviso toma o lugar do formulário: "Só a Equipe e a Coordenação reservam esta máquina. Peça a um bolsista."
- **Minhas reservas** (`/minhas-reservas`): "Próximas" e "Histórico", com o motivo e o autor de um cancelamento da Equipe ou da manutenção, e o botão "Cancelar" (com confirmação) nas que ainda não começaram.
- **Reservas** (`/reservas`, Equipe): as reservas de todos, com os filtros por máquina e por pessoa (ficam na URL), as abas "Próximas" e "Histórico" e, em cada uma, o operador, o solicitante, a descrição e o motivo e o autor de um cancelamento. Não há botão de cancelar: só o dono cancela.
- **Treinamentos** (`/treinamentos`, Equipe): escolhe-se a pessoa (a busca acha pelo nome ou pelo e-mail) e aparecem os treinamentos dela como "Válido até", "Vencido em" ou "Revogado em", com quem registrou. Dá para registrar um treinamento (renovar é registrar outro; os tipos que não exigem treinamento não são oferecidos) e revogar um válido, com o motivo e o aviso de que as reservas futuras dela no tipo serão canceladas. Ninguém registra o próprio treinamento.
- **Manutenções** (`/manutencoes`, Equipe): escolhe-se a máquina e aparece a lista, com a situação "Prevista", "Em andamento", "Encerrada" ou "Cancelada". Ao registrar, "Agora (parar a máquina)" não manda o `inicio`, e "Num horário" manda `inicio` e `fim`; a tela avisa que as reservas ativas do intervalo, inclusive a em andamento, são canceladas. Uma manutenção que se sobrepõe a outra mostra o 409 com o motivo. Encerrar pede confirmação.
- **Máquinas e itens** (`/maquinas`, Coordenação): os tipos (com a duração máxima do projeto pessoal e a caixa "Exige treinamento") e as máquinas, com formulários para criar e alterar. O formulário da máquina tem "Quem pode reservar" (Todos, Equipe e Coordenação, ou Só Coordenação) e "Disponibilidade": "Sempre disponível", ou os dias da semana com o horário de abrir e o de fechar. A lista mostra a janela e o papel de cada uma. O nome repetido mostra o 409 no campo. Desativar uma máquina com reservas que ainda não acabaram mostra o 409 com a lista das reservas, a dica "Para tirar a máquina de uso agora, registre uma manutenção." e o link para as manutenções dela.
- **Pessoas** (`/pessoas`, Coordenação): a lista com busca, um seletor de papel e "Salvar" por pessoa. O 409 da última Coordenação mostra o motivo e devolve o seletor ao papel atual. Mudar o próprio papel pede confirmação, e o menu e a página mudam na hora.

O menu segue o papel: todo mundo vê "Início", "Agenda" e "Minhas reservas", a Equipe vê também "Reservas", "Treinamentos" e "Manutenções", e a Coordenação vê ainda "Máquinas e itens" e "Pessoas". Quem digita o endereço de uma página de outro papel vê "Esta página não é do seu papel.", sem pedido à API.

## Como rodar

Precisa do Docker.

```bash
cp .env.example .env
# edite o .env e preencha:
#   POSTGRES_PASSWORD   senha do banco
#   JWT_CHAVE           chave dos tokens (gere com: openssl rand -base64 48)
#   COORDENACAO_EMAIL e COORDENACAO_SENHA   a primeira Coordenação (senha com 15+ caracteres)
#   EXEMPLO_SENHA       senha das três pessoas de exemplo (15+ caracteres; opcional)
docker compose up --build
```

- Saúde da API: <http://localhost:5080/saude> (200 `Healthy`, ou 503 se o banco cair)
- Documentação interativa: <http://localhost:5080/scalar> (o OpenAPI fica em `/openapi/v1.json`)
- PostgreSQL no host: porta `5433` (a `5432` fica livre para outro banco)

**A interface (Blazor).** O Compose sobe o banco e a API; o Web roda à parte, na sua porta fixa:

```bash
docker compose up --build
dotnet run --project src/ReservaMakerspace.Web   # em outro terminal
```

Abra <http://localhost:5180> e entre com uma das pessoas de exemplo (`aluna@makerspace.example`, `bolsista@makerspace.example` ou `coordenadora@makerspace.example`), com a senha de `EXEMPLO_SENHA` do seu `.env`. A URL da API (`http://localhost:5080/`) vem de `wwwroot/appsettings.Development.json` do Web. A API só aceita chamadas do navegador vindas da origem permitida: no Compose, `Cors__Origens__0` (`http://localhost:5180`), e fora dele, `Cors:Origens` na configuração. Sem nenhuma origem configurada, o CORS fica desligado.

Sem a senha do banco ou sem a chave no `.env`, o Compose para com "Defina POSTGRES_PASSWORD no .env" ou "Defina JWT_CHAVE no .env". Sem `COORDENACAO_EMAIL` e `COORDENACAO_SENHA`, a API sobe sem Coordenação (e avisa no log): ninguém consegue definir papéis.

**Dados de exemplo.** O Compose sobe com 5 tipos de equipamento, 8 máquinas (o Scanner 3D vem inativo, para mostrar esse caso) e uma pessoa em cada papel. A Cortadora a laser só aceita reserva da Equipe e da Coordenação (o aluno pede ao bolsista). O tipo "Estação de solda" não exige treinamento, tem duração máxima de 4 h e duas máquinas, "Estação de solda 1" e "Estação de solda 2", disponíveis de segunda a sexta, das 8h às 18h. Todas usam a senha de `EXEMPLO_SENHA`, que fica só no seu `.env`:

| Pessoa | E-mail | Papel |
|---|---|---|
| Ana Aluna | `aluna@makerspace.example` | Usuário |
| Beto Bolsista | `bolsista@makerspace.example` | Equipe |
| Carla Coordenadora | `coordenadora@makerspace.example` | Coordenação |

Os treinamentos de exemplo (as datas são relativas ao momento da subida) mostram as três situações:

| Pessoa | Treinamentos |
|---|---|
| Ana Aluna | Impressora 3D FDM (válido, há 2 meses), Cortadora a laser (vencido, há 13 meses, renovação pendente) e Impressora 3D de resina (revogado há 7 dias, "Descarte de resina fora do recipiente.") |
| Beto Bolsista | os 4 tipos (válidos, há 6 meses) e um registro antigo de Impressora 3D FDM (vencido, há 18 meses, o histórico antes da renovação) |
| Carla Coordenadora | Cortadora a laser (válido, há 1 mês) |

As reservas de exemplo (horas cheias de Brasília, contadas a partir do dia da subida) mostram as situações e as duas finalidades:

| Pessoa | Máquina | Quando | Finalidade e situação |
|---|---|---|---|
| Ana Aluna | Impressora FDM 1 | amanhã, 9h às 13h | Pessoal, "Suporte de celular", ativa |
| Ana Aluna | Impressora FDM 3 | ontem, 14h às 18h | Pessoal, ativa (já passou: o histórico) |
| Ana Aluna | Impressora de resina | há 5 dias, 10h às 12h | Pessoal, cancelada pela Equipe ("Treinamento revogado", pelo Beto, há 7 dias) |
| Ana Aluna | Impressora FDM 2 | depois de amanhã, 10h às 14h | Pessoal, cancelada pela própria Ana |
| Beto Bolsista | Cortadora a laser | amanhã, 14h às 18h | Demanda do parque, solicitante "Prof. Daniel (TCC de Engenharia)", ativa |
| Beto Bolsista | Impressora de resina | daqui a 3 dias, 8h às 16h | Demanda do parque, ativa |
| Carla Coordenadora | Cortadora a laser | daqui a 2 dias, 10h às 11h | Pessoal, ativa |
| Beto Bolsista | Estação de solda 1 | o próximo dia útil a partir de amanhã, 14h às 16h | Pessoal, ativa (um item sem treinamento, dentro da janela) |

A Ana fica com uma reserva pessoal futura, e assim dá para demonstrar mais uma antes do limite de 2. A reserva da solda é do Beto, e não da Ana, para ela não chegar ao limite. Num banco do Compose que já tem tipos, os exemplos novos (a solda e o papel da cortadora) não entram: os dados de exemplo só são criados quando não há nenhum tipo.

Sem `EXEMPLO_SENHA`, entram só os tipos e as máquinas. Os treinamentos e as reservas de exemplo só entram se o banco ainda não tiver nenhum treinamento (ou nenhuma reserva), e só para as pessoas e as máquinas que existirem. Como as datas são contadas a partir da subida que os criou, num banco que dura meses elas envelhecem: o "válido, há 2 meses" um dia vence, e as reservas de "amanhã" um dia ficam no passado. Os dados de exemplo só são criados, nunca alterados: subir de novo não duplica nada, e uma máquina renomeada ou uma pessoa rebaixada continuam como estão. Fora do Compose, a opção `DadosDeExemplo:Aplicar` vem desligada (só o `appsettings.Development.json` a liga).

**Entrar no Scalar:** faça `POST /auth/login` com o e-mail e a senha da Coordenação, copie o `token` da resposta e cole no campo *Bearer* de autenticação do Scalar. Dali em diante, as chamadas já vão com o token. Ele vale 60 minutos.

Rotas públicas: `POST /auth/cadastro` (cria sempre um Usuário), `POST /auth/login`, `POST /auth/demo` (só no modo demonstração), `/saude`, `/saude/vivo`, `/openapi/v1.json` e `/scalar`. Todas as outras exigem login.

- `/saude/vivo` responde 200 sem consultar o banco. Serve ao *health check* do Render e ao aviso de servidor acordando do Web.
- **Limite de tentativas:** login, cadastro e demonstração somam no máximo 10 pedidos por minuto por IP (`LimiteDeTentativas:PorMinuto`). Acima disso, a API responde 429, com `Retry-After`.

**Modo demonstração** (`Demo__Ativa=true`, **só na produção**; ADR 0013). A cada subida, a API apaga os dados de todas as tabelas e recria os exemplos, com a Ana, o Beto e a Carla sem senha. `POST /auth/demo` com `{ "papel": "Usuario" }` (ou `Equipe`, ou `Coordenacao`) devolve o mesmo token do login para a conta daquele papel. Mudar o papel de uma dessas três contas responde 422. Sem o modo, `/auth/demo` responde 404. **Nunca ligue o modo no Compose: ele apaga o banco.**

Rotas de tipos e máquinas (o `GET` vale para qualquer pessoa logada; o `POST` e o `PUT`, só para a Coordenação):

| Rota | O que faz |
|---|---|
| `GET /tipos-de-equipamento`, `GET /tipos-de-equipamento/{id}` | Lista (por nome) e consulta um tipo |
| `POST /tipos-de-equipamento`, `PUT /tipos-de-equipamento/{id}` | Cria e altera (`nome`, `duracaoMaximaPessoalMinutos`, de 15 a 10 080, e `exigeTreinamento`) |
| `GET /equipamentos`, `GET /equipamentos/{id}` | Lista (por tipo e nome) e consulta uma máquina, inclusive as inativas |
| `POST /equipamentos`, `PUT /equipamentos/{id}` | Cria e altera (`nome`, `tipoId`, `ativo`, `papelMinimo` e `janela`) |

Não há `DELETE`: desativar uma máquina (`ativo: false`) não apaga o histórico. O `PUT` substitui o recurso inteiro, então todos os campos são obrigatórios. Nome repetido responde 409, e um `tipoId` que não existe, 400.

Os campos do 1.12 (ADR 0014):
- `exigeTreinamento` (tipo, obrigatório): `true` ou `false`. Se falso, a regra do treinamento não vale para as máquinas do tipo.
- `papelMinimo` (máquina, obrigatório): `Usuario` (todos), `Equipe` (Equipe e Coordenação) ou `Coordenacao`.
- `janela` (máquina, opcional): `{ "dias": ["Monday"], "abreAs": "08:00", "fechaAs": "17:00" }`, ou `null` quando a máquina aceita reserva a qualquer hora. Os dias são o `DayOfWeek` do .NET, em inglês, e a tela os mostra em português. Os horários são "HH:mm", no horário de São Paulo.
- Os 400, com `errors` por campo: falta `exigeTreinamento` ou `papelMinimo`; `dias` vazio ou repetido; falta `abreAs` ou `fechaAs`; `abreAs` não é antes de `fechaAs`; horário com segundos.
- As respostas trazem os mesmos campos. Mudar a janela, o papel mínimo ou o `exigeTreinamento` não mexe nas reservas já feitas.

Rotas de pessoas e papéis:

| Rota | Quem | O que faz |
|---|---|---|
| `GET /usuarios` | Equipe | Lista as pessoas (nome, e-mail e papel). A Coordenação também lê, porque os papéis são cumulativos. A Equipe precisa dela para achar a pessoa de um treinamento (ADR 0010) |
| `PUT /usuarios/{id}/papel` | Só a Coordenação | Define o papel. Rebaixar a última Coordenação responde 409 |

Rotas de treinamentos:

| Rota | Quem | O que faz |
|---|---|---|
| `POST /treinamentos` | Equipe | Registra `{ usuarioId, tipoId }`; vale 12 meses a partir do registro. Ninguém registra o próprio (422); pessoa ou tipo inexistente, 400 |
| `GET /treinamentos`, `GET /treinamentos/{id}` | Equipe | Lista (filtro opcional `?usuarioId=`) e consulta um treinamento |
| `POST /treinamentos/{id}/revogacao` | Equipe | Revoga com `{ motivo }` (até 500 caracteres); revoga também os outros ainda válidos da pessoa no tipo. Já revogado ou vencido, 409 |
| `GET /me/treinamentos` | Qualquer pessoa logada | Só os treinamentos da própria pessoa, com a situação, quem registrou e, se houver, quem revogou e por quê |

"Equipe" vale também para a Coordenação. Não há `PUT` nem `DELETE`: o histórico não se apaga, e revogar é a única mudança. Revogar também cancela, na mesma transação, as reservas ativas da pessoa nas máquinas do tipo que ainda não começaram (`CanceladaPelaEquipe`, motivo "Treinamento revogado"); a reserva em andamento continua, e parar a máquina na hora é uma manutenção (1.7).

Rotas de reservas:

| Rota | Quem | O que faz |
|---|---|---|
| `POST /reservas` | Qualquer pessoa logada | Reserva `{ equipamentoId, inicio, fim, finalidade, solicitante?, descricao?, motivoDesmarcacao? }` e responde 201 com `Location`. O operador é sempre quem pede. `finalidade` é `ProjetoPessoal` ou `DemandaDoParque` (esta só para a Equipe e a Coordenação; o `solicitante` e o `motivoDesmarcacao` só nela, e o motivo tem até 500 caracteres) |
| `GET /reservas/{id}` | O dono ou a Equipe | Consulta uma reserva; a de outra pessoa responde 403 |
| `GET /me/reservas` | Qualquer pessoa logada | As próprias reservas, inclusive as canceladas e o motivo, do início mais recente para o mais antigo |
| `POST /reservas/{id}/cancelamento` | Só o dono | Cancela, sem corpo, antes do início (`CanceladaPeloDono`). Já cancelada ou já começada, 409; a Equipe também recebe 403 (a reserva de outra pessoa só sai por uma desmarcação, no `POST /reservas`) |
| `GET /reservas` | Equipe | Lista as de todos, com os filtros opcionais `?usuarioId=` e `?equipamentoId=` |

Os horários precisam trazer o fuso (`2026-12-01T10:00:00-03:00` ou `...Z`): sem ele a resposta é 400, porque o .NET leria o horário no fuso do servidor, que muda de máquina para máquina. A API grava e devolve em UTC. A ordem dos códigos de erro de `POST /reservas`: formato (400), papel (403: primeiro a regra 7, depois o papel mínimo da máquina, como "Cortadora a laser: só a Equipe e a Coordenação reservam."), regras (422: o início no passado, a máquina inativa, a janela, o treinamento e os limites do projeto pessoal e da demanda) e, por último, a agenda (409, com a lista `conflitos` de cada reserva que cruza, no formato da agenda, e `maquinasLivres`; os campos extras que a Equipe vê estão no parágrafo da agenda, abaixo). Os limites são inclusivos: começar agora, durar exatamente a máxima do tipo, começar em exatamente 7 dias e acabar exatamente no último instante do treinamento são aceitos. A janela de disponibilidade vale para todos e para as duas finalidades: a reserva precisa caber inteira nela (início e fim no mesmo dia, num dia marcado; abrir e fechar exatos são aceitos), senão 422, como "Estação de solda 1 só aceita reservas seg–sex, das 8h às 18h.". O dia e a hora são os de São Paulo. O treinamento só é exigido quando o tipo da máquina o exige, e a API não recusa o registro de treinamento num tipo que não exige: só a tela deixa de oferecê-lo. Desativar ou trocar o tipo de uma máquina com reservas ativas que ainda não acabaram (`PUT /equipamentos/{id}`) responde 409 com a mesma lista `conflitos`; renomear e reativar continuam livres.

Rotas de disponibilidade e agenda (qualquer pessoa logada):

| Rota | O que faz |
|---|---|
| `GET /disponibilidade?tipoId=&inicio=&fim=` | As máquinas **ativas** do tipo sem reserva nem manutenção ativa que cruze `[inicio, fim)`, em ordem de nome, no formato do `GET /equipamentos`. Sem nenhuma livre, a lista vem vazia. Sem limite de janela. Fica de fora a máquina que não aceitaria a reserva de quem pergunta: fora da janela de disponibilidade ou com papel mínimo acima do papel dele. A lista `maquinasLivres` dos 409 e a trava 2 da desmarcação seguem a mesma regra. `tipoId` que não existe, 400 |
| `GET /equipamentos/{id}/agenda?de=&ate=` | `{ equipamentoId, equipamentoNome, de, ate, reservas, manutencoes }`: as reservas e as manutenções ativas que cruzam `[de, ate)` (inclusive a que começou antes e a que acaba depois), em ordem de início. Janela de até 31 dias (exatamente 31 passa; 1 segundo a mais, 400). Máquina inexistente, 404; máquina inativa tem agenda |

Os três parâmetros de cada rota são obrigatórios e os horários exigem o fuso, como no corpo (na URL, o `+` vira espaço: use `Z`, `-03:00` ou `%2B03:00`). Cada reserva da agenda traz `inicio`, `fim` e `finalidade`; a Equipe e a Coordenação veem também `reservaId`, `operadorNome` e `solicitante`. O Usuário vê esses três só nas reservas dele (nas dos outros eles nem aparecem no JSON), e assim a tela marca "sua reserva" sem expor ninguém. A lista `conflitos` dos 409 tem a mesma forma. Toda reserva da agenda e da lista `conflitos` traz também `minha` (`true` só nas reservas de quem pede, inclusive para a Equipe, que vê o `reservaId` de todas): é com ele que a tela pinta "Sua reserva" sem um segundo pedido. Para o navegador, a API responde CORS só às origens de `Cors:Origens` (o *preflight* não leva token, então o CORS vem antes da autenticação).

Rotas de manutenção (todas da Equipe e da Coordenação):

| Rota | O que faz |
|---|---|
| `POST /equipamentos/{id}/manutencoes` | Registra `{ inicio?, fim, motivo }` e responde 201 com `Location`. Sem `inicio`, a manutenção começa agora ("parar a máquina agora"); com ele, não pode ser no passado (422). O `motivo` é obrigatório (até 500 caracteres). Máquina inexistente, 404; máquina inativa também aceita. Outra manutenção ativa no intervalo, 409 com a lista `manutencoes` |
| `POST /manutencoes/{id}/encerramento` | Sem corpo. Em andamento, o fim passa a ser agora e ela continua ativa; ainda não começou, fica `Cancelada`. Já acabou ou já cancelada, 409. Qualquer pessoa da Equipe encerra, e não só quem registrou |
| `GET /equipamentos/{id}/manutencoes` | Todas as da máquina, inclusive as canceladas e as passadas, do início mais recente para o mais antigo |
| `GET /manutencoes/{id}` | Consulta uma manutenção, com quem registrou e quem encerrou |

A manutenção cancela, na mesma transação do registro, as reservas ativas da máquina que cruzam `[inicio, fim)`: `CanceladaPorManutencao`, com o motivo da manutenção, quem registrou e quando. Ficam intactas as que só encostam nas bordas, as já canceladas (com o motivo de antes) e as de outra máquina. O dono vê o cancelamento em `GET /me/reservas`; a resposta 201 não lista as reservas canceladas, que a Equipe vê em `GET /reservas?equipamentoId=`. Encerrar não traz as reservas de volta. Enquanto a manutenção está ativa, o `POST /reservas` que cruza o intervalo responde 409 com "A máquina está em manutenção nesse horário." (uma reserva encostada é aceita), e a máquina sai do `GET /disponibilidade` e da lista `maquinasLivres`. Todo 409 de agenda traz agora `conflitos`, `maquinasLivres` e `manutencoes` (vazia quando não há manutenção). Uma demanda com `motivoDesmarcacao` sobre uma manutenção recebe 409 "Uma manutenção não se desmarca.", e nada é cancelado. A agenda traz as manutenções ativas que cruzam a janela, em `manutencoes`, com `manutencaoId`, `inicio`, `fim` e `motivo`, iguais para todo mundo (quem registrou só aparece nas rotas da Equipe).

**Desmarcação.** Uma demanda do parque que cruza só reservas pessoais pode levar `motivoDesmarcacao`. Sem o motivo (ou só com espaços), o resultado é o 409 de sempre, com `conflitos` e `maquinasLivres`, para a tela perguntar. Com o motivo, as travas rodam nesta ordem, e cada recusa é um 409 com a mensagem no `detail` (nada é cancelado):

1. algum conflito é uma demanda do parque: "Uma demanda do parque não desmarca outra." (uma manutenção no intervalo recusa antes de tudo, com "Uma manutenção não se desmarca.");
2. alguma pessoal começa em até 24 h (o limite é estrito: só se desmarca quem começa em *mais* de 24 h; uma reserva em andamento também recusa);
3. outra máquina ativa do tipo está livre no intervalo inteiro: o 409 cita a máquina e a lista em `maquinasLivres`.

Cada conflito dessa lista traz o campo `minha`, como na agenda. Passando as três, as pessoais viram `CanceladaPelaEquipe` (com o motivo, quem desmarcou e quando) e a demanda é criada, tudo na mesma transação. O dono vê o cancelamento e o motivo em `GET /me/reservas`. Se o dono cancelou no meio do caminho, a demanda sai do mesmo jeito e o cancelamento dele fica como está. A ordem dos códigos do `POST /reservas` não muda: 400, 403, 422 e 409.

## Como testar

```bash
dotnet test
```

Com o Docker aberto: os testes de integração sobem um PostgreSQL 17 real em container (Testcontainers). Os testes de unidade e os do Web não usam Docker. São 1051 testes, entre unidade, integração e Web. O projeto `Testes.Web` usa bUnit para os componentes (com um `HttpMessageHandler` falso e um relógio falso) e testes comuns para o fuso, o formatador em português e as regras do painel; roda junto no `dotnet test`. A conferência no navegador do 1.12 (banco descartável, dados de exemplo, desktop e 375 px, três papéis) achou um defeito que os testes de componente não pegaram (ver o roteiro de entrevista). A conferência anterior (login, painel, agenda, os 409, cancelar, as telas da Equipe e da Coordenação, o foco do teclado e o celular a 375 px) foi feita à parte, contra um PostgreSQL descartável. A do deploy usou a imagem Docker limitada a 0,1 CPU e 512 MB, como no Render, e o Web publicado servido com os cabeçalhos do Pages (`wrangler pages dev`). Ela cobriu os três botões, a trava, a faixa com a API parada e a CSP sem violação no console.

## Publicação

```mermaid
flowchart LR
    Navegador -->|arquivos estáticos| Pages["Cloudflare Pages<br/>(Blazor, _headers com a CSP)"]
    Navegador -->|HTTP + JWT| Render["Render<br/>(API em Docker, 512 MB)"]
    Render --> Neon[("Neon<br/>PostgreSQL 17")]
    CI["GitHub Actions<br/>(push na main)"] -->|deploy hook| Render
    CI -->|wrangler pages deploy| Pages
```

- **Quando publica:** no `push` na `main`, depois dos testes e da imagem, o job `publicacao` faz o `dotnet publish` do Web e grava na CSP o *hash* do `importmap` (`scripts/hash-do-importmap.sh`). Em seguida, chama o *deploy hook* do Render e envia o Web ao Pages. Os três segredos (`RENDER_DEPLOY_HOOK`, `CLOUDFLARE_API_TOKEN` e `CLOUDFLARE_ACCOUNT_ID`) ficam só no environment `producao` do GitHub.
- **Variáveis no Render** (nenhuma no repositório):
  - `ConnectionStrings__Makerspace` (o endereço direto do Neon, com `SSL Mode=Require`);
  - `PGPASSWORD` e `Jwt__Chave`;
  - `Demo__Ativa=true`;
  - `Cors__Origens__0` (a URL do Pages);
  - `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`, para o limite de tentativas ver o IP do visitante, e não o do proxy;
  - `PORT=8080`.
- **O Web em produção:** a URL da API e `Demo:Ativa` vêm de `wwwroot/appsettings.Production.json`, que o `dotnet publish` usa por padrão.
- **Subida a frio:** medida no Docker a 0,1 CPU e 512 MB, a API respondeu em 31 s com o esquema pronto e em 45 s no primeiro deploy (ADR 0012). Em produção, do primeiro pedido com a API dormindo até a resposta, foram 27,8 s e 28,5 s em duas medições.

## Arquitetura

```mermaid
flowchart LR
    Web["ReservaMakerspace.Web<br/>(Blazor WebAssembly)"] -->|HTTP + JWT| Api
    Web -.-> Contratos["ReservaMakerspace.Contratos<br/>(DTOs)"]
    subgraph Api["ReservaMakerspace.Api"]
        Controllers --> Dominio["ReservaMakerspace.Dominio<br/>(regras puras)"]
        Controllers --> Contratos
        Controllers --> EF["EF Core + Npgsql"]
    end
    Contratos --> Dominio
    EF --> PG[("PostgreSQL 17")]
```

- `Dominio` guarda as regras (hoje, o `Intervalo` semiaberto, o `Papel`, o tipo de equipamento, a máquina (com o papel mínimo e a janela de disponibilidade), o treinamento com a validade e a revogação e a reserva com as regras da criação e o cancelamento, e as travas da desmarcação) sem depender de banco nem de web, e por isso tem testes de unidade rápidos, sem Docker.
- `Contratos` guarda os DTOs de pedido e resposta, compartilhados com o Blazor. Referencia só o `Dominio`.
- `Web` é o Blazor WebAssembly *standalone*: só arquivos estáticos, que falam com a API por HTTP e JWT e usam os DTOs de `Contratos`. Guarda a sessão no `sessionStorage`, mostra os horários no fuso de São Paulo e tem CSS próprio, com a fonte IBM Plex hospedada em `wwwroot/fontes/` (licença SIL Open Font License 1.1, no `LICENSE.txt` da mesma pasta).
- `Api` expõe as rotas, autentica (Identity e JWT), aplica as migrations na subida e responde os erros em ProblemDetails, com títulos em português.
- `Testes.Integracao` sobe a API inteira (`WebApplicationFactory`) contra um PostgreSQL real em container.
- `Testes.Web` testa o Web: bUnit para os componentes e testes comuns para o fuso e o formatador. Não precisa de Docker nem de navegador.

## Decisões

- [0001. Estrutura da solução](docs/decisoes/0001-estrutura-da-solucao.md)
- [0002. Migrations na subida da API](docs/decisoes/0002-migrations-na-subida-da-api.md)
- [0003. Login com Identity e JWT](docs/decisoes/0003-login-com-identity-e-jwt.md)
- [0004. Dados de exemplo na subida](docs/decisoes/0004-dados-de-exemplo-na-subida.md)
- [0005. Um relógio só](docs/decisoes/0005-um-relogio-so.md)
- [0006. Concorrência nas reservas](docs/decisoes/0006-concorrencia-nas-reservas.md)
- [0007. Desmarcação na criação da reserva](docs/decisoes/0007-desmarcacao-na-criacao-da-reserva.md)
- [0008. Manutenção e a trava da máquina](docs/decisoes/0008-manutencao-e-a-trava-da-maquina.md)
- [0009. Blazor standalone e a sessão](docs/decisoes/0009-blazor-standalone-e-a-sessao.md)
- [0010. Telas por papel](docs/decisoes/0010-telas-por-papel.md)
- [0011. A Bancada mais ousada](docs/decisoes/0011-a-bancada-mais-ousada.md)
- [0012. Hospedagem gratuita e publicação pelo CI](docs/decisoes/0012-hospedagem-gratuita-e-publicacao-pelo-ci.md)
- [0013. Modo demonstração](docs/decisoes/0013-modo-demonstracao.md)
- [0014. Janela e papel mínimo na máquina](docs/decisoes/0014-janela-e-papel-minimo-na-maquina.md)

## Roteiro de entrevista

- **Por que testar contra um PostgreSQL real, e não um banco em memória?** A primeira migração cria a extensão `btree_gist`, que é a base da restrição que vai impedir reservas sobrepostas no próprio banco. Um banco em memória não tem isso. O Testcontainers sobe o mesmo PostgreSQL 17 do Compose.
- **Por que o `Intervalo` é semiaberto e usa `DateTimeOffset`?** Uma reserva que termina às 10:00 não pode conflitar com outra que começa às 10:00. E a comparação é entre instantes, não entre relógios locais: um teste confere `10:00-03:00` contra `13:30Z`.
- **O que acontece quando falta configuração ou o banco cai?** Sem a connection string, a API não sobe e diz qual variável configurar. Com o banco fora do ar, `/saude` responde 503 em segundos. Sem a senha no `.env`, o Compose nem sobe o banco.
- **Por que não a Clean Architecture completa?** Neste tamanho de domínio, várias camadas só repassariam chamadas. Separei o que importa testar, que são as regras (ver o ADR 0001).
- **Aplicar migrations na subida não é arriscado?** Com uma instância, não. Com várias, a migração iria para um passo próprio do deploy (ver o ADR 0002).
- **Como os segredos ficam fora do repositório?** O `.env` é ignorado, o `.env.example` vai sem senha nem chave, a API recebe a senha do banco, a chave do JWT e a senha da Coordenação por variável de ambiente, e a imagem roda com um usuário sem privilégio. Sem a chave (ou com menos de 32 caracteres), a API não sobe e diz o que configurar.
- **Por que o papel não vai dentro do token?** Porque um token vale 60 minutos, e uma Coordenação rebaixada continuaria agindo como Coordenação até ele vencer, podendo até se promover de novo. A API relê o papel no banco a cada pedido: custa uma consulta pela chave primária e faz promover e rebaixar valerem na hora (ver o ADR 0003).
- **Como se garante que sempre sobra uma Coordenação?** A troca de papel roda numa transação que trava as linhas das Coordenações (`SELECT … FOR UPDATE`, em ordem de id) antes de contar. Sem a trava, duas Coordenações rebaixando uma à outra ao mesmo tempo passariam as duas na contagem. Um teste dispara os dois pedidos juntos, e removi a trava para ver o teste falhar.
- **Por que toda rota exige login por padrão?** Uma `FallbackPolicy` exige usuário autenticado, e só as rotas públicas são marcadas. Um controller novo sem `[Authorize]` já nasce protegido, e um teste lista as rotas anônimas e confere que são só as esperadas.
- **O que impede alguém de se cadastrar como Coordenação?** O pedido de cadastro não tem campo de papel (um `"papel"` extra no JSON é ignorado), e a primeira Coordenação vem de variáveis de ambiente. Se o e-mail dela já foi cadastrado por outra pessoa, a API não promove essa conta e a subida falha.
- **Como o nome fica único sem diferenciar maiúsculas e minúsculas?** "Impressora FDM 2" e "impressora fdm 2" são o mesmo nome, mas os acentos contam. Uso uma colação ICU não determinística (`und-u-ks-level2`) nas colunas `nome`, com índice único. Um `UNIQUE` comum diferenciaria a caixa, e um índice em `lower(nome)` seria fácil de esquecer numa consulta.
- **De onde vem o 409 do nome repetido?** Do próprio índice único: a API grava e traduz a violação (`PostgresException` 23505, pelo nome do índice) em 409. Consultar antes de gravar deixaria uma janela entre conferir e gravar, e dois pedidos simultâneos com o mesmo nome dariam 500. Um teste dispara os dois juntos e confere um 201 e um 409.
- **Por que os dados de exemplo só criam e não vêm numa migração?** Uma migração levaria os dados para a produção, e não gera o hash da senha. A classe de exemplo roda na subida, só quando a configuração manda, usa o `UserManager` e nunca altera nem apaga: uma máquina renomeada ou uma pessoa rebaixada não voltam ao que eram (ver o ADR 0004).
- **Por que o `PUT` exige todos os campos?** Se `ativo` fosse opcional, um `PUT` feito só para renomear reativaria sem querer uma máquina inativa. Com o recurso inteiro no pedido, cada campo é uma decisão explícita.
- **Por que revogar um treinamento revoga os outros da mesma pessoa no tipo?** Quem renovou antes de vencer tem dois registros válidos. Revogando só um, a pessoa continuaria treinada pelo outro. A revogação roda numa transação que trava as linhas da pessoa no tipo (`SELECT … FOR UPDATE`, em ordem de id), e dois pedidos simultâneos dão um 200 e um 409. O registro já vencido continua vencido.
- **Por que a data de validade fica gravada na linha, e o intervalo é semiaberto?** O treinamento vale em `[realizadoEm, validoAte)`, como os intervalos das reservas: nos 12 meses exatos já está vencido. Gravar `validoAte` deixa o 1.5 comparar com o fim da reserva direto no SQL, e uma mudança futura na regra não altera os treinamentos já feitos. A situação, ao contrário, nunca é gravada: sai do relógio na consulta. Um treinamento de 29/02 vale até 28/02 do ano seguinte.
- **Como se testa "vence em 12 meses" sem esperar um ano?** Todo "agora" da API vem do `TimeProvider`, e os testes o trocam por um `FakeTimeProvider` e o avançam. Isso inclui a validação do JWT, por um `LifetimeValidator`, porque a propriedade `TimeProvider` da biblioteca é interna (ver o ADR 0005). O preço é uma fábrica de testes com banco próprio, mais lenta.
- **Como duas pessoas não reservam a mesma máquina no mesmo horário?** Em duas camadas. A criação da reserva roda numa transação que trava a linha da máquina (`SELECT … FOR NO KEY UPDATE`) antes de procurar conflitos: o segundo pedido espera, vê a reserva do primeiro e recebe 409 com a lista. E uma restrição de exclusão do PostgreSQL (`EXCLUDE USING gist` sobre `tstzrange(inicio, fim, '[)')`, só para as reservas ativas) é a garantia final para qualquer caminho que escape da trava. A trava sozinha depende de todo caminho lembrar de travar, e a restrição sozinha daria ao perdedor um 409 sem a lista. Um teste dispara os pedidos juntos, em várias rodadas, e outro viola a restrição por SQL direto (ver o ADR 0006).
- **E se alguém reserva no mesmo instante em que o treinamento dela é revogado?** A reserva trava as linhas de treinamento da pessoa no tipo em modo compartilhado (`FOR SHARE`) e a revogação as trava em modo exclusivo (`FOR UPDATE`), então uma espera a outra. Se a reserva chega primeiro, a revogação a cancela na mesma transação; se a revogação chega primeiro, a reserva encontra o treinamento revogado e responde 422. Nunca sobra reserva ativa e futura de quem perdeu o treinamento, e um teste confere isso a cada rodada.
- **Por que `FOR NO KEY UPDATE` e uma ordem fixa das travas?** `FOR NO KEY UPDATE` põe em fila quem trava a mesma linha, mas não segura quem só grava uma linha com chave estrangeira apontando para ela (a checagem da chave estrangeira usa `FOR KEY SHARE`). Com `FOR UPDATE`, quem grava uma linha apontando para a pessoa (registrar um treinamento dela, ou ela mesma revogar um) esperaria a reserva terminar. E toda transação pega as travas na mesma ordem (máquina, treinamentos, pessoa e, no 1.6, as linhas das reservas em ordem de id, para os `UPDATE` de várias linhas da desmarcação e da revogação), o que evita deadlock: num teste, com `FOR UPDATE` na pessoa e essa trava antes da dos treinamentos, a Equipe que revoga o próprio treinamento enquanto reserva caiu em deadlock (erro 40P01), porque a revogação esperava a reserva e a reserva esperava a revogação. O limite de 2 reservas pessoais precisa da trava na pessoa: sem ela, três pedidos simultâneos em máquinas diferentes passariam todos.
- **O que acontece com a reserva em andamento de quem teve o treinamento revogado?** Continua. A impressão já está rodando, e cancelá-la deixaria a máquina livre na agenda com a peça ainda sendo impressa. A revogação cancela só o que não começou. Para parar a máquina na hora, a Equipe registra uma manutenção (1.7), o mesmo caminho que a spec dá para tirar uma máquina de uso.
- **Por que a desmarcação está dentro da criação da reserva, e não numa rota própria?** Uma rota que desmarca, seguida do `POST` da demanda, seriam dois pedidos: entre eles, outra pessoa pega o horário liberado, ou o segundo falha e deixa a reserva desmarcada sem demanda. Dentro do `POST /reservas`, o `UPDATE` que cancela as pessoais e o `INSERT` da demanda rodam na mesma transação, sob a trava da máquina que a criação já pegou, e o commit vem no fim (ver o ADR 0007).
- **Como o teste prova que é uma transação só?** Uma fábrica de teste registra, por `ConfigureDbContext`, um interceptador de comandos do EF Core. Depois de montar o cenário, o teste o arma para falhar todo `INSERT` em `reservas`: o `UPDATE` da desmarcação já rodou quando o `INSERT` da demanda falha. A resposta é 500, e a reserva pessoal continua `Ativa`, sem motivo nem data de cancelamento. Desarmado, o mesmo pedido desmarca e cria, o que mostra que a falha era a única coisa no caminho. Um segundo gancho do mesmo interceptador faz o dono cancelar no meio do pedido, e o teste confere que o `UPDATE ... WHERE situacao = 'Ativa'` não sobrescreve o cancelamento dele.
- **Por que a trava 2 (outra máquina livre) não trava as outras máquinas do tipo?** A trava 2 só precisa saber se existe outra máquina do tipo livre. Travar todas as máquinas do tipo para ter essa certeza poria em fila todas as reservas do tipo, para um ganho que não aparece no tamanho de um makerspace. Lendo sem travar, o pior caso é uma desmarcação feita quando aquela máquina acabou de ficar livre, ou uma sugestão de máquina que alguém acabou de pegar, e a tela tenta de novo. Nunca há sobreposição, porque isso quem garante é a trava da máquina pedida e a restrição de exclusão. Um detalhe que os testes de concorrência pegaram: a própria máquina pedida fica fora dessa consulta, porque, se a reserva em conflito for cancelada no meio, a máquina pedida pareceria "outra" máquina livre.
- **Por que toda recusa da desmarcação é 409, e não 422?** O pedido não tem erro de regra de negócio: o horário está ocupado, e é isso que o 409 diz. Cada recusa só explica por que esse conflito não se resolve desmarcando (outra demanda, menos de 24 h, outra máquina livre). Assim a tela trata uma coisa só, um 409 com `conflitos` e `maquinasLivres`, e a ordem 400, 403, 422 e 409 do `POST /reservas` não muda.
- **Como se testa a borda das 24 h?** As travas ficam numa classe do domínio (`Desmarcacao`) que recebe o "agora" por parâmetro, e os testes de unidade usam o `FakeTimeProvider`: 24 h e 1 s desmarca, exatamente 24 h e 23 h 59 min 59 s recusam. O mesmo vale na API, com a fábrica de relógio falso. O relógio só anda para a frente, e por isso o teste faz primeiro a borda que desmarca e deixa a reserva em andamento para o fim.
- **Por que a manutenção usa a mesma trava da máquina que a reserva?** Porque o que se quer evitar é uma reserva ativa dentro de uma manutenção ativa, e isso só se evita se os dois caminhos que gravam na agenda ficarem em fila. Registrar a manutenção trava a linha da máquina (`FOR NO KEY UPDATE`) antes de ler o que decide, exatamente como a criação da reserva: se a reserva chegou antes, a manutenção a vê e a cancela; se chegou depois, a reserva vê a manutenção e recebe 409. Encerrar também trava, para a regra ser uma só ("toda escrita de manutenção passa pela trava") e dois encerramentos darem um 200 e um 409 (ver o ADR 0008).
- **Por que há restrição de exclusão entre duas manutenções, e não entre uma reserva e uma manutenção?** Uma restrição de exclusão só enxerga uma tabela, e a reserva e a manutenção moram em tabelas diferentes. Entre manutenções, a restrição (`EXCLUDE USING gist`, só nas ativas) é a garantia final, no mesmo molde das reservas, e um teste a viola por SQL direto. Entre reserva e manutenção só a trava da máquina garante, e isso está dito como o ponto fraco no ADR. As alternativas (a manutenção como uma linha de `reservas` com outra finalidade, ou um *trigger*) misturariam dois conceitos ou teriam a mesma corrida.
- **O que acontece com a reserva em andamento quando a máquina é parada?** É cancelada também (`CanceladaPorManutencao`). A máquina quebrou, e manter a reserva ativa deixaria a agenda dizendo que alguém a está usando. O dono vê o cancelamento, com o motivo e quem registrou, em `GET /me/reservas`; não há aviso por e-mail. Quem registra "agora" não manda o `inicio`: o servidor usa o relógio dele, porque o horário do navegador chegaria alguns milissegundos no passado e seria recusado.
- **Como o encerramento decide entre encurtar e cancelar?** Pelo relógio, no domínio: se a manutenção está em andamento, o fim passa a ser o agora e ela continua ativa; se ainda não começou, fica cancelada. A que começa exatamente agora conta como "não começou", porque mudar o fim para o agora deixaria o intervalo vazio e violaria o `CHECK (fim > inicio)`. Já acabou ou já cancelada dá 409. Os testes usam o `FakeTimeProvider` nas bordas: no início, um segundo depois dele, um segundo antes do fim e no fim.
- **Por que Blazor WebAssembly *standalone* e não Blazor Server?** O Server depende de uma conexão sempre aberta com um servidor, e a API dorme no plano gratuito do Render. No WebAssembly, a tela é só arquivo estático (Cloudflare Pages) e só as chamadas precisam acordar a API. O preço é o CORS: o navegador só deixa o Web chamar a API se ela permitir a origem. Ele é ligado só quando há origens configuradas, e vem antes da autenticação, porque o *preflight* não leva token e toda rota exige login (ver o ADR 0009).
- **Por que `sessionStorage` e não `localStorage`?** O computador do laboratório é compartilhado. Com `localStorage`, quem fechasse a aba deixaria a sessão aberta por até 60 min, e a próxima pessoa reservaria em nome dela. O `sessionStorage` acaba com a aba; o custo é entrar de novo em cada aba nova. O risco que sobra é o de todo token acessível ao JavaScript: o Razor codifica a saída e o app não usa `MarkupString`. O usuário e o papel vêm da resposta de login, sem decodificar o JWT, porque quem valida o token é a API.
- **Como a tela mostra o horário de São Paulo com a API em UTC?** A API grava e devolve UTC. A classe `Horarios` converte de e para `America/Sao_Paulo` e calcula o início da semana (segunda 00:00 em São Paulo), o `de`/`ate` do pedido e o corte por dia (uma reserva das 22h às 2h vira dois blocos). Os nomes de dias e meses saem de um formatador em português feito à mão, sem a cultura do navegador, e o "agora" vem de um `TimeProvider`. Por isso os testes não dependem do fuso nem da cultura da máquina: a revisão rodou os do Web num Linux com `TZ=Asia/Tokyo` e passaram.
- **Como um 409 vira uma sugestão na tela?** Todo erro da API passa por um leitor único de `ProblemDetails`. Um 409 com `manutencoes` vira "A Impressora FDM 3 está em manutenção das 13:00 às 16:00 (Troca do bico).". Com `maquinasLivres`, cada máquina vira um botão que repete o mesmo pedido nela e abre a agenda dela. Para a Equipe, numa demanda do parque que só cruza reservas pessoais, aparece o campo do motivo, e "Desmarcar e reservar" reenvia o pedido com `motivoDesmarcacao`.
- **Como o aviso "Sua sessão expirou" deixou de se perder?** Duas navegações disputavam: o manipulador de HTTP (no 401) e o redirecionamento das páginas protegidas, e a última ganhava, sem o aviso. Agora o motivo do fim da sessão (`Expirou` ou `Saiu`) é gravado num lugar só, o `ServicoDeSessao`, e um único componente leva ao login lendo esse motivo. A revisão independente achou o problema, junto com o vencimento pelo relógio (o token descartado antes do pedido, e a API respondendo 401 sem o app saber que era expiração).
- **Se o Web esconde as telas, o que impede alguém de chamar a API?** A API. O Web só esconde o que a pessoa não pode usar, e o `[Authorize(Roles = ...)]` evita que ela veja uma tela que só mostraria erro. Cada rota mantém a sua política (Equipe ou Coordenação) e responde 403 a quem não tem o papel, e toda rota exige login por padrão. O papel é lido do banco a cada pedido, então um navegador adulterado não ganha nada (ver os ADRs 0003 e 0010).
- **Por que a Equipe pode ver a lista de pessoas?** Para registrar um treinamento, o `POST /treinamentos` pede o `usuarioId`, e um aluno novo, sem treinamento, não aparece em nenhuma outra rota. Liberei o `GET /usuarios` para a Equipe (a troca de papéis continua só da Coordenação). O custo é a Equipe ver o e-mail de todos, que também separa duas pessoas com o mesmo nome. Descartei a busca pelo e-mail exato, que expõe menos mas exige digitá-lo sem erro, e uma rota só com id e nome, ambígua quando há nomes iguais (ver o ADR 0010).
- **Como "parar a máquina agora" evita o erro de início no passado?** Nesse modo o corpo sai sem o `inicio`, e a API usa o relógio dela. O relógio do navegador chegaria alguns milissegundos atrasado, e a API recusaria o pedido com 422. A reserva em andamento é cancelada junto, e a Equipe encerra a manutenção quando a máquina volta.
- **O que acontece quando a Coordenação muda o próprio papel?** A tela pede confirmação e, no 200 do `PUT`, o Web atualiza o usuário guardado na sessão, e o menu e a página mudam na hora. Como a API lê o papel do banco a cada pedido, sem isso o Web mostraria telas que a API já recusa. Se for **outra** Coordenação a mudar o papel, o Web só descobre no próximo login, e as telas mostram o 403 da API até lá (ver o ADR 0010).
- **Por que hospedar a fonte no próprio site, e não usar o Google Fonts?** Com um CDN, cada visita faria um pedido a um terceiro, que fica sabendo quem abriu o site. Isso é ruim para a privacidade (LGPD) e cria mais uma dependência no deploy. Os quatro arquivos `.woff2` da IBM Plex, só com o alfabeto latino, somam uns 89 KB, vêm do próprio Web e ficam no cache do navegador. O `font-display: swap` mostra o texto na fonte do sistema enquanto a Plex chega (ver o ADR 0011).
- **Por que o painel inicial não pediu uma rota nova na API?** As rotas que já existiam respondem tudo: `GET /me/reservas`, `GET /me/treinamentos`, `GET /reservas` e `GET /equipamentos`. As contas (as próximas 3, o mais recente por tipo, os 30 dias para vencer, o corte do dia de hoje em São Paulo) ficam numa classe estática do Web, testada nas bordas com o relógio falso. O Usuário nem faz os pedidos da Equipe, porque a API responderia 403. O custo é ler a lista inteira de reservas para achar as de hoje, até a API ganhar um filtro por período.
- **Como mudar o visual inteiro sem quebrar os testes?** A maior parte da mudança foi CSS. As classes e os textos que os testes leem continuaram, e as classes novas se somaram às antigas, em vez de trocá-las. Por isso os testes de comportamento passaram intactos, e só mudaram de propósito as asserções do destino depois do login e do link "Início". O CSS em si não tem teste automático: foi conferido no navegador, no desktop e a 375 px, nos três papéis.
- **Como o recrutador entra sem uma senha publicada?** Uma chave, `Demo:Ativa`, ligada só no Render, abre o `POST /auth/demo`. Ele recebe só o papel e devolve o mesmo token do login para a conta de exemplo daquele papel. Como o token sai do mesmo emissor, a demonstração passa pelas mesmas regras e permissões de uma conta real. As três contas nem têm senha, então não há segredo no repositório nem no site. Sem a chave, a rota responde 404 (ver o ADR 0013).
- **Se as contas são compartilhadas, um visitante não estraga a demonstração do outro?** A mesma chave faz a API apagar os dados e recriar os exemplos a cada subida. Como a API dorme depois de 15 minutos sem uso, quem a acorda é uma visita nova, e cada visita começa com o parque arrumado. Uma tarefa agendada poderia nunca rodar com a API dormindo. Além disso, o papel das três contas fica travado (422), para ninguém rebaixar o Beto e esconder a Equipe dos outros. Desativar uma máquina continua livre: é o que se quer experimentar.
- **Por que uma chave só para as quatro coisas do modo demonstração?** Para elas nunca ficarem ligadas pela metade, como a rota de demonstração num banco que nunca é limpo. A chave nasce falsa, e um teste confere que, sem ela, a subida não apaga nada, porque ligada num banco de verdade ela o apagaria.
- **Como o limite de tentativas enxerga o IP do visitante atrás do proxy do Render?** Com a variável `ASPNETCORE_FORWARDEDHEADERS_ENABLED`, que liga o tratamento do `X-Forwarded-For` que o ASP.NET Core já tem. Ele usa só a última entrada do cabeçalho, a que o proxy do Render acrescenta, e um valor falsificado pelo visitante fica à esquerda, ignorado. No Compose ela fica desligada, porque lá não há proxy, e confiar no cabeçalho deixaria qualquer um escapar do limite. O 429 grava o IP no log, para conferir isso uma vez em produção.
- **Como a CSP funciona com o Blazor sem liberar script em linha?** O Blazor precisa de `'wasm-unsafe-eval'` para compilar o WebAssembly, e o `index.html` tem um único script em linha, o `importmap`, gerado na publicação com os nomes dos arquivos. Um script calcula o *hash* dele depois do `dotnet publish` e o grava no `_headers` do Pages. Antes, troca CRLF por LF, como o navegador faz ao ler o HTML: sem isso, o arquivo gerado no Windows daria um *hash* que o navegador recusaria (ver o ADR 0012).
- **A API .NET sobe a tempo com 0,1 CPU?** Medi antes de otimizar: com o Docker limitado a 0,1 CPU e 512 MB, ela respondeu em 31 s com o esquema pronto, usando uns 67 MB de memória. Como ficou abaixo da meta de 60 s, o ReadyToRun não entrou. No Render, o arranque a frio inteiro ficou em uns 28 s. Enquanto ela acorda, o Web mostra uma faixa com um contador e tenta de novo a cada 5 s.
- **Por que o papel mínimo e a janela são colunas da máquina, e não uma tabela de janelas?** Hoje existe uma janela por máquina, igual em todos os dias marcados, e o `CHECK` do banco garante que ela é coerente (as três colunas nulas juntas, ou preenchidas, com a lista de dias não vazia e abrir antes de fechar). Uma tabela com uma linha por dia daria um horário diferente por dia, mas traria uma junção em toda consulta de máquinas, para uma necessidade que ninguém tem. O preço é conhecido: se um dia precisar de horários diferentes, troca-se as colunas por uma tabela e migra-se o que existe (ver o ADR 0014).
- **Por que a janela fica no domínio, e a consulta de máquinas livres a aplica em memória?** A regra "a reserva cabe inteira na janela" precisa valer igual na criação da reserva, no `GET /disponibilidade`, nos 409 e na trava 2 da desmarcação. Num objeto do domínio, o `Comporta`, ela é testada sem banco, com as bordas, e os dois lugares a chamam. A consulta filtra por tipo, ativa, reserva e manutenção em SQL e aplica o papel e a janela às poucas máquinas do tipo que sobram. Repetir a regra e o fuso em SQL daria duas cópias, que acabam divergindo.
- **O que o fuso tem a ver com o dia da semana?** A reserva chega e é gravada em UTC, mas a janela é do parque. Uma reserva das 21h às 23h de segunda em São Paulo é 00h–02h de terça em UTC. Se a regra olhasse o UTC, uma janela só de segunda recusaria essa reserva. A janela converte para `America/Sao_Paulo` antes de olhar o dia e a hora, e um teste confere os dois lados (aceita numa janela de segunda, recusa numa de terça). Conferi que a imagem de produção traz os dados de fuso, para não mexer no Dockerfile.
- **O que a conferência no navegador pega que o teste de componente não pega?** No 1.12, o Blazor entrega o valor de um `<input type="time">` como "HH:mm:ss" no evento de mudança, e o formulário só aceitava "HH:mm": o horário ia vazio, e a API respondia 400. Os testes de componente simulavam "08:00", o que o navegador real não manda, e passavam. O formulário passou a aceitar os dois formatos e a mandar sempre "HH:mm". Um teste que simula a entrada herda a suposição de quem o escreveu.

## Próximos passos

- Redefinir os dados da demonstração também de tempos em tempos, enquanto a API fica acordada.
- Cache imutável para os arquivos de `_framework`, que já trazem o *hash* no nome.
- Um filtro por período em `GET /reservas`, para o painel não ler a lista inteira.
- Juntar o código repetido das telas (leitura dos erros de formulário, carregamento do catálogo de tipos e máquinas e o estilo das etiquetas de situação).

## Como foi feito

Desenvolvido com apoio de ferramentas de IA, com as decisões e a revisão feitas por mim.
