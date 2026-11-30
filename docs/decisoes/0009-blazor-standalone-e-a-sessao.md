# 0009. Blazor standalone e a sessão

Status: aceita · Incremento 1.8 · 2026-11-27

## Contexto
A API está completa (1.1 a 1.7), e o 1.8 traz a primeira interface: login, agenda semanal por máquina, reservar e cancelar. Quatro escolhas moldam tudo o que vem depois: onde o Blazor roda e como a API o aceita (CORS), onde a sessão fica, em que fuso a tela fala e como se escreve o visual. A spec (§3) já previa arquivos estáticos no Cloudflare Pages e a API no Render, e o parque é um lugar só, com computadores compartilhados no laboratório.

## Decisão

**Blazor WebAssembly *standalone* e CORS por configuração.** O projeto `Web` é só arquivos estáticos que falam com a API por HTTP e JWT, usando os DTOs de `Contratos`. Como roda noutra origem (agora a porta 5180; no 1.10, o Cloudflare Pages), a API ganhou CORS, lido de `Cors:Origens` (no Compose, `Cors__Origens__0`). Sem nenhuma origem configurada o CORS nem é ligado, como antes. Só as origens da lista recebem os cabeçalhos, com qualquer método e cabeçalho (`Authorization` e `Content-Type`). O `UseCors` vem **antes** da autenticação: toda rota exige login (a `FallbackPolicy`) e o *preflight* (`OPTIONS`) não leva token, então, se a autenticação viesse primeiro, o navegador receberia 401 e bloquearia a chamada de verdade.

**O campo `minha`.** Cada reserva da agenda e da lista `conflitos` dos 409 traz `minha: true|false`, calculado no `Visivel` que já existia. A Equipe vê o `reservaId` de todas as reservas, então só o `reservaId` não diz quais são dela; o campo evita um segundo pedido na tela e não expõe ninguém (para o Usuário, só diz o que o `reservaId` já dizia).

**Sessão no `sessionStorage`, sem decodificar o JWT.**
- A resposta de login inteira (token, `expiraEm` e o usuário com o papel) fica no `sessionStorage`, atrás de uma interface (`IArmazenamentoDaSessao`), e acaba com a aba. O computador do laboratório é compartilhado: com `localStorage`, quem fechasse a aba deixaria a sessão aberta por até 60 min.
- Um `AuthenticationStateProvider` próprio monta o usuário e o papel a partir dessa sessão, sem decodificar o JWT. Quem valida o token é a API, a cada pedido.
- Um `DelegatingHandler` põe o `Authorization: Bearer` em toda chamada e trata o 401 num lugar só. Ele não manda o token no login e não trata o 401 do login ("E-mail ou senha incorretos.") como sessão expirada. No WebAssembly não há `IHttpClientFactory` sem pacote extra, então o `HttpClient` é montado à mão com esse manipulador.
- **O fim da sessão tem um motivo, guardado num lugar só.** O `ServicoDeSessao` guarda `Expirou` ou `Saiu`, e um único componente (`RedirecionarParaLogin`) leva ao login, lendo esse motivo para decidir se mostra "Sua sessão expirou. Entre de novo.". Antes era assim: dois pontos navegavam ao mesmo tempo, o manipulador de HTTP (no 401) e o redirecionamento das páginas protegidas, e o último ganhava, então o aviso se perdia. Havia também o vencimento pelo relógio: o token era descartado antes do pedido, a API respondia 401 e o app não sabia que era expiração. Com o motivo gravado antes de qualquer navegação e um só ponto que redireciona, a corrida some. Um 401 atrasado, depois do "Sair", não troca o motivo.

**Fuso fixo `America/Sao_Paulo`, formatador próprio, `TimeProvider`.** A API fala UTC (spec §4.1); a tela mostra e lê sempre em São Paulo, qualquer que seja o fuso do navegador, com a nota "Horários de São Paulo". A classe `Horarios` concentra a conversão, o início da semana (segunda 00:00 em São Paulo), o `de`/`ate` em UTC do pedido e o corte de um intervalo por dia (uma reserva das 22h às 2h vira dois blocos). Os nomes de dias e meses saem de um formatador em português feito à mão, sem a cultura do navegador (o Blazor carrega só parte dos dados de cultura). O "agora" vem do `TimeProvider` (ADR 0005), e os testes usam o `FakeTimeProvider`. A revisão independente rodou os testes do Web num Linux com `TZ=Asia/Tokyo` e `LANG=en_US.UTF-8`, e todos passaram.

**CSS próprio, direção "Bancada", sem biblioteca de componentes.** Os tokens ficam em variáveis CSS num arquivo só (`wwwroot/css/app.css`), e cada componente tem o seu `.razor.css` (CSS isolado do Blazor). Fontes do sistema, sem baixar fonte nem chamar CDN.

## Alternativas consideradas
- **Blazor Server** (em vez de WebAssembly standalone): depende de uma conexão sempre aberta com um servidor, e a API dorme no plano gratuito do Render (spec §3). Em WebAssembly, a tela é estática e só as chamadas precisam acordar a API.
- **Servir o Blazor pela própria API** (mesma origem, sem CORS): contraria a spec (estáticos no Cloudflare Pages, API no Render) e acoplaria o deploy dos dois.
- **Pôr o `UseCors` depois da autenticação:** o *preflight* sem token receberia 401.
- **O Blazor buscar `GET /me/reservas` e cruzar os ids, em vez do `minha`:** custa um pedido a mais por tela e obriga a manter as duas listas em sincronia depois de reservar ou cancelar.
- **Sessão no `localStorage`:** sobrevive à aba fechada, o que num computador compartilhado deixa a próxima pessoa reservando em nome da anterior.
- **Sessão só na memória:** perderia o login a cada recarga da página.
- **Decodificar o JWT no navegador para ler o usuário e o papel:** duplicaria o formato do token no cliente e daria a impressão de que o navegador decide algo. A resposta de login já traz o usuário.
- **Mostrar o horário no fuso do navegador:** o parque fica num lugar só, e quem está em outro fuso leria o horário errado da máquina. Fixar São Paulo também evita testes que dependem da máquina.
- **Usar a cultura do navegador para os nomes de dias e meses:** o Blazor carrega só parte dos dados de cultura, conforme o idioma do navegador, e o resultado variaria de uma máquina para outra (e dos testes).
- **MudBlazor ou Fluent UI Blazor:** trazem um visual pronto, difícil de levar à direção escolhida.
- **Bootstrap do modelo:** pesa no download e não seria usado.

## Consequências
- O Web é só arquivos estáticos e fala com a API pela origem configurada. Trocar de ambiente é trocar a URL da API (no Web) e a lista de origens (na API). O Dockerfile continua publicando só a API.
- O motivo do fim da sessão tem um dono só. Um caminho novo que precise mandar a pessoa ao login chama o `ServicoDeSessao` e deixa o redirecionamento ao componente único, em vez de navegar por conta própria.
- Cada pedido que sai do Web passa pelo manipulador, e todo erro da API passa por um leitor único de `ProblemDetails`. O 409 vira explicação na tela (manutenção, máquina livre, motivo da desmarcação).
- **Pior:** a sessão acaba com a aba e não se renova. Sem refresh token, a pessoa entra de novo depois de 60 min, e em cada aba nova.
- **Pior:** o token fica acessível ao JavaScript da página, como qualquer token no navegador. Um XSS o roubaria. A defesa é o Razor codificar toda saída e o app não usar `MarkupString`; não há cookie `HttpOnly` que o proteja.
- **Pior:** o fuso fixo mostra o horário do parque mesmo para quem está em outro fuso. Quem reservar de fora do Brasil precisa saber que a tela fala em São Paulo (a nota "Horários de São Paulo" está na agenda).
