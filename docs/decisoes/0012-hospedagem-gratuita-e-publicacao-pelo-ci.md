# 0012. Hospedagem gratuita e publicação pelo CI

Status: aceita · Incremento 1.11 · 2026-12-01

## Contexto
O C1 precisava de um link público, sem custo mensal (anti-objetivo da spec) e sem segredo no repositório. O J1, o outro projeto do portfólio, já passou por esse caminho: Cloudflare Pages, Render e Neon. Os planos gratuitos foram conferidos de novo em 2026-12-01, nas páginas oficiais:
- **Render:** 512 MB, 0,1 CPU, 750 h/mês por workspace; dorme depois de 15 min sem tráfego e acorda em ~1 min.
- **Neon:** 1 GB e 100 CU-h/mês por projeto; suspende depois de 5 min.
- **Pages:** 20 mil arquivos e 25 MiB por arquivo.

Três perguntas apareceram:
- Uma API .NET sobe a tempo com 0,1 CPU?
- Como o site avisa que a API está acordando?
- Como a publicação sai só do que passou nos testes?

## Decisão
**Render + Neon + Cloudflare Pages**, escolha do Arthur:
- **API:** vai para o Render como Web Service Docker, com a mesma imagem do Compose, em Virginia.
- **Banco:** fica num projeto próprio do Neon, em AWS us-east-1, no PostgreSQL **17** (o padrão do Neon passou a ser o 18, e os testes rodam no 17), com a extensão `btree_gist` que a restrição das reservas usa. A conexão usa o endereço direto (as migrações na subida precisam de uma sessão comum), com `SSL Mode=Require` e a senha em `PGPASSWORD`.
- **Blazor:** sai do `dotnet publish` como arquivos estáticos e vai para o Pages. Sem `404.html` na raiz, o Pages devolve o `index.html` nas rotas do Blazor.

**Medir antes de otimizar.** Com `docker run --cpus=0.1 --memory=512m`, contra um PostgreSQL descartável e com o modo demonstração ligado (ADR 0013), a API respondeu em `/saude/vivo` em **31 s** com o esquema já criado, que é o caso de acordar, e em **45 s** no primeiro deploy, usando uns 67 MB de memória. Como ficou abaixo da meta de 60 s (o Render ainda soma ~1 min), o ReadyToRun não entrou. Em produção, do primeiro pedido com a API dormindo até a resposta, foram 27,8 s e 28,5 s em duas medições. A conferência foi feita pelos ids UUIDv7 dos dados de exemplo, que mostraram que a subida veio do próprio pedido.

**O aviso de servidor acordando.**
- A rota `/saude/vivo` responde 200 sem consultar o banco. O *health check* do Render e o Web a usam sem acordar o Neon à toa. O `/saude` continua consultando o banco.
- Ao abrir o app, o Web chama `/saude/vivo`. Sem resposta em 3 s, aparece a faixa "Acordando o servidor gratuito… pode levar até 2 minutos (N s)", e o Web tenta de novo a cada 5 s, por até 3 min.
- Enquanto isso, "Entrar" e os botões de demonstração esperam.
- Os tempos vêm de um `TimeProvider`, e os testes controlam o relógio.

**Cabeçalhos de segurança no Pages** (`wwwroot/_headers`). A CSP não aceita script em linha (`'unsafe-inline'`), porque o token da sessão fica no `sessionStorage`. Mesmo assim, ela libera duas coisas que o Blazor precisa:
- `'wasm-unsafe-eval'`, para o navegador compilar o WebAssembly;
- o *hash* do único script em linha, o `importmap` que a publicação gera com os nomes dos arquivos.

Como o `importmap` muda a cada publicação, o script `scripts/hash-do-importmap.sh` calcula o *hash* depois do `dotnet publish` e o grava no `_headers`. Antes, ele troca CRLF por LF, como o navegador faz ao ler o HTML; sem isso, o `index.html` gerado no Windows daria um *hash* que o navegador recusaria. O `style-src` aceita estilo em linha, porque o Blazor aplica atributos `style` pelo DOM.

**O IP do visitante atrás do proxy, sem código.** O limite de tentativas conta por IP (ADR 0013). No Render, a variável `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` liga o tratamento do `X-Forwarded-For` que o ASP.NET Core já tem, e ele usa só a última entrada, a que o proxy acrescenta. No Compose ela fica desligada: lá não há proxy, e confiar no cabeçalho deixaria qualquer um escapar do limite.

**Publicação pelo CI.** O job `publicacao` do `ci.yml` depende dos jobs de testes e da imagem e roda só em `push` na `main`, no environment `producao`, com permissão só de leitura. Os passos:
1. o `dotnet publish` do Web e o script do *hash* (se o build falhar, nada é publicado);
2. o *deploy hook* do Render, que compila o Dockerfile da `main` (o auto-deploy fica desligado);
3. o `wrangler` com versão fixa, que envia o Web ao Pages.

Os segredos (`RENDER_DEPLOY_HOOK`, `CLOUDFLARE_API_TOKEN` só com Pages:Edit e `CLOUDFLARE_ACCOUNT_ID`) ficam só nesse environment. A connection string e a chave do JWT ficam só no painel do Render.

## Alternativas consideradas
- **Azure App Service F1** (1 GB, 60 min de CPU por dia): contaria a favor numa vaga .NET, mas pede uma conta nova (cartão, ou o Azure for Students), e a página oficial não confirma que o F1 aceita contêiner.
- **Front no Workers Static Assets**, que a Cloudflare recomenda para projetos novos: num site estático, não traz ganho sobre o Pages, que não tem aviso de descontinuação.
- **Manter a API acordada com pedidos periódicos:** gastaria as 750 h divididas com o J1 e vai contra o espírito do plano gratuito. O aviso resolve a espera.
- **`'unsafe-inline'` no `script-src`:** dispensaria o script do *hash*, mas deixaria a porta aberta para script injetado.
- **Publicar à mão:** menos configuração agora, mas a publicação pode esquecer um passo ou sair de uma branch errada.

## Consequências
- O visitante que chega com a API dormindo espera uns 30 s (28 s nas medições em produção), avisado pela faixa. Depois disso, as páginas respondem na hora.
- **Pior:** as 750 h do Render são somadas com a API do J1. As duas dormem quando ninguém usa, mas, se as horas ou a banda acabarem, as duas param até o mês seguinte.
- **Pior:** o Render compila a imagem depois do *hook* e leva alguns minutos. Nesse meio-tempo, o front novo pode falar com a API antiga, o que não quebra nada enquanto as mudanças forem compatíveis.
- **Pior:** o "Entrar" também espera o `/saude/vivo` no desenvolvimento; com a API parada, o login não habilita.
- O script do *hash* não tem teste automático: foi conferido numa publicação real, por um segundo cálculo, e no navegador, sem violação de CSP no console.
