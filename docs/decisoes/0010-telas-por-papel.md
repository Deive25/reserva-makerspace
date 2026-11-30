# 0010. Telas por papel

Status: aceita · Incremento 1.9 · 2026-11-29

## Contexto
O 1.9 traz as telas da Equipe (todas as reservas, treinamentos e manutenções) e da Coordenação (tipos, máquinas e papéis). Três perguntas apareceram. Como a Equipe acha a pessoa a quem vai registrar um treinamento, se a lista de pessoas era só da Coordenação? Como o menu e as páginas seguem o papel sem que o navegador pareça decidir o que cada pessoa pode fazer? E o que o Web faz quando a Coordenação muda o próprio papel, já que a API lê o papel do banco a cada pedido (ADR 0003) e o Web guarda o usuário na sessão (ADR 0009)?

## Decisão

**A Equipe lê `GET /usuarios`.** O `POST /treinamentos` pede o `usuarioId`, e um aluno novo, sem treinamento, não aparece em nenhuma outra rota. Então a leitura da lista passou da política `Coordenacao` para a política `Equipe` (a Coordenação continua lendo, porque os papéis são cumulativos). A resposta não mudou: nome, e-mail e papel. O e-mail fica porque separa duas pessoas com o mesmo nome. A escolha é do Arthur. O `PUT /usuarios/{id}/papel` continua só da Coordenação, e um teste confere o 403 da Equipe.

**Menu e páginas por papel, com a API decidindo.**
- O cabeçalho mostra "Agenda" e "Minhas reservas" para todo mundo, "Reservas", "Treinamentos" e "Manutenções" para a Equipe e a Coordenação, e "Máquinas" e "Pessoas" só para a Coordenação.
- Cada página usa `[Authorize(Roles = ...)]` com os nomes de uma classe só, a `Papeis` (`Equipe` vale "Equipe,Coordenacao" e `Coordenacao` vale "Coordenacao"). Os papéis são cumulativos, e o `Roles` aceita qualquer um da lista, então a Coordenação entra onde a Equipe entra.
- O roteador separa dois casos. Quem não entrou vai ao login, como no 1.8. Quem entrou sem o papel da página vê "Esta página não é do seu papel.", com um link para a agenda: não vai ao login e nenhum pedido sai para a API.
- **O Web só esconde, e quem decide é a API.** Cada rota da Equipe e da Coordenação mantém a sua política, e um 403 vindo da API aparece na tela com o `detail`.

**A mudança do próprio papel.** A pessoa confirma ("Você deixa de ser Coordenação e perde o acesso a esta página."), e, no 200 do `PUT`, o Web atualiza o usuário guardado na sessão (`AtualizarUsuarioAsync`, que grava e avisa o provedor de autenticação). O menu e a página mudam na hora. Sem isso, o Web continuaria mostrando telas que a API já recusa, porque a API lê o papel do banco a cada pedido.

## Alternativas consideradas
- **Uma busca pelo e-mail exato (`GET /usuarios?email=`):** expõe menos, mas obriga a digitar o e-mail sem erro.
- **Uma rota nova só com o id e o nome:** fica ambígua quando há nomes iguais.
- **Redirecionar ao login quem entrou sem o papel:** a pessoa já está logada, e o login a faria pensar que a sessão caiu. A página avisa o motivo.
- **Esconder só o menu, sem proteger a página:** quem digitasse o endereço veria a tela abrir, falhar em cada pedido e mostrar vários 403.
- **Buscar `GET /me` a cada tela para renovar o papel:** custa um pedido a mais em toda navegação para cobrir uma situação rara.

## Consequências
- O Web só esconde, e a API decide cada pedido. O `Roles` das páginas existe para a pessoa não ver uma tela que só mostraria 403, e a política de cada rota é o que de fato protege os dados. A revisão independente tirou cada peça e conferiu que algum teste falha.
- O papel e a política têm um nome só (`Papeis` no Web, `Politicas` na API), e um papel novo mexe nesses dois lugares.
- **Pior:** a Equipe vê o e-mail de todas as pessoas, o que antes era só da Coordenação. É o custo de achar a pessoa sem digitar o e-mail certo.
- **Pior:** o papel guardado na sessão fica velho até o próximo login quando **outra** Coordenação o muda. Até lá, o menu mostra telas que a API recusa, e elas mostram o 403 com o `detail`. Renovar o papel pelo `GET /me` depois de um 403 fica para depois.
