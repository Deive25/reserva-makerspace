# 0011. A Bancada mais ousada

Status: aceita · Incremento 1.10 · 2026-11-30

## Contexto
Com as telas do 1.9 prontas, o site funcionava, mas parecia cru. Em tela larga, o conteúdo ficava grudado à esquerda e a direita ficava vazia. Os títulos eram pequenos, os cartões chapados, os botões pesavam mais que o conteúdo, e as telas vazias tinham só uma frase. O deploy (1.11) vai pôr o site num link público, e a primeira impressão conta. Três perguntas apareceram. Até onde mudar o visual que o Arthur aprovou no 1.8? De onde vem a fonte nova? E o que a primeira tela depois do login mostra, se a API não tem uma rota de "resumo"?

## Decisão

**Manter as cores da Bancada e concentrar a ousadia num lugar só, o cabeçalho.** O papel, o verde do tapete de corte, o laranja de segurança, a fita da manutenção e o vermelho dos erros continuam. O cabeçalho virou o tapete: mais alto, com a grade, uma régua na borda de baixo (só CSS), a marca com "Itec Park", o selo do papel de quem está logado e as abas, com a ativa recortada no papel da página. O resto ficou calmo e organizado:
- o conteúdo centralizado, até 1200 px;
- cada título com uma linha que explica a tela;
- as listas em grade, que ocupam a largura;
- os cartões como fichas de oficina, com a borda de baixo mais grossa;
- os rótulos sem caixa alta e os botões secundários neutros;
- as telas vazias com um quadro tracejado e um ícone.

O login ganhou duas metades: o tapete diz o que o sistema faz, e o formulário fica ao lado. A escolha é do Arthur, a partir de um mockup comparado com as capturas de antes.

**A IBM Plex hospedada no próprio Web.** São quatro arquivos `.woff2` (Sans 400, 600 e 700 e Mono 500), só com o alfabeto latino, que cobre os acentos. Vêm do Fontsource 5.3.0 e ficam em `wwwroot/fontes/`, com a licença OFL da IBM, e somam uns 89 KB. O `@font-face` usa `font-display: swap`, com a Segoe UI e a Consolas como reserva enquanto a fonte chega. O download foi autorizado pelo Arthur.

**Um painel inicial por papel, sem mudar a API.** A raiz (`/`), que só redirecionava para a agenda, virou o painel, e o login leva para ele:
- todos veem as próximas reservas (até 3) e um treinamento por tipo, com o aviso "Vence em breve" a 30 dias ou menos;
- a Equipe e a Coordenação veem também "Hoje no parque" (as reservas que cruzam o dia de hoje em São Paulo) e quantas máquinas aceitam reservas.

O painel usa só rotas que já existiam (`GET /me/reservas`, `GET /me/treinamentos`, `GET /reservas` e `GET /equipamentos`). As contas de data ficam numa classe estática (`RegrasDoPainel`), testada nas bordas com o relógio falso. O Usuário nem faz os pedidos da Equipe, e cada quadro carrega e falha sozinho.

**Mudar o visual sem quebrar os testes.** A maior parte da mudança é CSS. As classes que os testes leem (`item`, `botao`, `vazio`, `aba`, `chip`, `nav`, `sair` e os `id` dos campos) continuam, e as classes novas (`cartao`, `botao-leve`) se somam a elas. Só mudaram de propósito as asserções do destino depois do login e do link "Início" no menu.

## Alternativas consideradas
- **Só polir a Bancada:** resolveria o espaço vazio, mas o site continuaria sem nada que se lembre dele.
- **Mudar de direção visual:** refaria o CSS das 8 telas e jogaria fora o que foi aprovado no 1.8.
- **Google Fonts por CDN:** cada visita faria um pedido a um terceiro, o que é ruim para a privacidade (LGPD) e cria mais uma dependência para o Cloudflare Pages.
- **Fontes do sistema:** zero arquivo novo, mas o visual fica menos marcante.
- **Uma rota de resumo na API para o painel:** um pedido só, mas uma rota nova, com testes de integração e regras de papel, para o que as rotas atuais já respondem.

## Consequências
- O primeiro acesso baixa uns 89 KB de fontes, e o navegador as guarda. Nenhum pedido sai para outro domínio.
- O painel mostra o que importa a cada papel logo depois do login, e a API continua decidindo cada pedido.
- O CSS não tem teste automático: ele foi conferido no navegador, no desktop e a 375 px, nos três papéis. Os testes cobrem a marcação, os textos e as regras do painel, e a revisão independente tirou cada regra e conferiu que algum teste falha.
- **Pior:** o painel lê a lista inteira de reservas para achar as de hoje, porque `GET /reservas` não tem filtro por período. Com os dados de um makerspace a lista é pequena, e o filtro fica para depois.
- **Pior:** no celular, as oito abas da Coordenação quebram em três linhas. Um menu recolhido fica para depois, se incomodar.
