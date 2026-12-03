# 0014. Janela de disponibilidade e papel mínimo na máquina, e o item como tipo sem treinamento

Status: aceita · Incremento 1.12 · 2026-12-02

## Contexto
O parque tem coisas que se reservam por horário e não são máquinas de oficina: uma estação de solda, um kit. Elas não exigem treinamento. Algumas máquinas, por outro lado, só podem ser reservadas por quem tem um papel mais alto (o aluno pede à Equipe, que reserva a cortadora). E algumas só funcionam em certos dias e horários. Três perguntas apareceram:
- Como cadastrar um "item" sem repetir a agenda, a trava e a disponibilidade da máquina?
- Onde guardar o papel mínimo e os dias e o horário em que a máquina aceita reserva?
- Em qual lugar do código vive a regra "a reserva cabe na janela", para a criação da reserva e a consulta de máquinas livres não divergirem?

## Decisão
**O item é uma máquina de um tipo que não exige treinamento** (escolha do Arthur). O treinamento já vale por tipo, então o tipo ganha `ExigeTreinamento` (`exige_treinamento`, verdadeiro por padrão), e a regra 3 da §4.2 só vale quando o tipo exige. No código e nas rotas continua tudo `Equipamento`; só a tela passa a dizer "Máquinas e itens".

**O papel mínimo e a janela são colunas da tabela de máquinas** (escolha do Arthur, "arquitetura A"):
- `papel_minimo` (texto, padrão `'Usuario'`). Os papéis são cumulativos (§4.5), então basta um mínimo: Usuário (todos), Equipe (Equipe e Coordenação) ou Coordenação. Vale para as duas finalidades.
- `dias_disponiveis` (`integer[]`, os `DayOfWeek` do .NET), `abre_as` e `fecha_as` (`time`). Um `CHECK`, `ck_equipamentos_janela`, exige as três nulas juntas (sem janela, 24 h como antes) ou preenchidas, com a lista não vazia e `abre_as < fecha_as`.
- No EF Core 10, a janela é um **tipo complexo opcional** da máquina, sem tabela nem chave própria. A migração `JanelaEPapelPorMaquina` tem padrões que preservam o comportamento de todas as linhas que já existem.

**A regra mora num objeto do domínio, `JanelaDeDisponibilidade.Comporta(inicio, fim)`**, que não conhece banco nem web:
- a reserva cabe **inteira**: início e fim no mesmo dia, num dia marcado, com `abre_as ≤ início` e `fim ≤ fecha_as` (abrir e fechar exatos valem);
- como `abre_as < fecha_as`, a janela nunca atravessa a meia-noite;
- o `Reserva.Criar` usa o método, e a consulta de máquinas livres também. A consulta filtra por tipo, ativa, reservas e manutenção no SQL e, sobre as poucas máquinas do tipo que sobram, aplica o papel e a janela **em memória**, com os mesmos métodos. Assim a regra não é repetida em SQL, e o `GET /disponibilidade`, a lista `maquinasLivres` dos 409 e a trava 2 da desmarcação (só conta como "outra máquina livre" a que aceitaria a reserva de quem pede) mudam juntos;
- o texto da janela ("seg–sex, das 8h às 18h") também sai do domínio, e a API e a tela o usam.

**O dia e a hora são os de São Paulo.** A janela está no horário do parque (`America/Sao_Paulo`), e a reserva chega em UTC: 21h–23h de segunda em São Paulo é 00h–02h de terça em UTC, e a regra precisa enxergar a segunda. O fuso fica num só lugar do domínio. A imagem `mcr.microsoft.com/dotnet/aspnet:10.0` traz `/usr/share/zoneinfo/America/Sao_Paulo` (conferido), então o Dockerfile não mudou.

**A ordem das respostas do `POST /reservas`:** o 400 do formato; os dois 403, a regra 7 e depois o papel mínimo ("Cortadora a laser: só a Equipe e a Coordenação reservam."); os 422, nesta ordem: regra 1 (início no passado), regra 2 (máquina ativa), **a janela** ("Estação de solda 1 só aceita reservas seg–sex, das 8h às 18h."), regra 3 (treinamento, só se o tipo exige) e regras 5 e 6; por último, o 409 da agenda. A máquina, com a janela e o papel, continua sendo lida depois da trava da linha (ADR 0006), então um `PUT` que muda a janela ao mesmo tempo fica em fila, e não cruza com a reserva.

**Mudar a janela, o papel mínimo ou o `ExigeTreinamento` não mexe nas reservas já feitas**, como já é a regra para a duração máxima e para o papel das pessoas (§4.6).

**Na tela**, o aviso fica no formulário de reserva (escolha do Arthur), não na agenda acinzentada. A máquina vedada para o papel de quem olha continua na lista e na agenda, como a inativa, e o aviso toma o lugar do formulário.

## Alternativas consideradas
- **Uma tabela de janelas, uma linha por dia:** permitiria um horário diferente por dia e mais de uma janela, mas traria uma tabela, uma chave estrangeira e uma junção em toda consulta de máquinas, para uma necessidade que ninguém tem hoje.
- **Restrições genéricas em JSON** (uma coluna `regras`): flexível, mas o banco não validaria nada (o `CHECK` da janela some), a regra viraria um interpretador, e cada tela e teste precisaria conhecer o formato.
- **O "item" como conceito novo**, com tabela e rotas próprias: repetiria a agenda, a trava e a disponibilidade da máquina. Como o treinamento já é por tipo, um tipo que não o exige cobre o caso.
- **O papel mínimo como uma lista de papéis marcados:** os papéis são cumulativos, então uma lista permitiria combinações que não fazem sentido (só a Equipe, e não a Coordenação).
- **Aplicar a janela em SQL na consulta de máquinas livres:** evitaria carregar as máquinas, mas repetiria a regra e o fuso em SQL, e duas cópias da regra acabam divergindo.

## Consequências
- Cada máquina diz quando e para quem aceita reserva, e a pessoa vê isso antes de errar. As máquinas, as reservas e os dados que já existiam não mudam.
- A regra da janela tem um dono só, testado sem banco, com as bordas e o fuso.
- **Pior:** um horário diferente por dia (seg–sex até as 18h, sábado até as 12h) exigiria trocar as colunas por uma tabela de janelas e migrar o que já existe.
- **Pior:** a janela não atravessa a meia-noite. Quem imprime à noite deixa a máquina sem janela, ou fica sem janela que o atenda.
- **Pior:** o texto da janela ("seg–sex", "17h30") é escrito à mão, em português, e não vem da cultura do sistema; um idioma novo exigiria mexer nele.
- **Pior:** a API não recusa o registro de treinamento num tipo que não exige treinamento. Só a tela deixa de oferecê-lo.
- **Pior:** mudar a janela deixa reservas já feitas fora dela, sem aviso nem cancelamento. É a mesma escolha da duração máxima: a regra vale daqui em diante.
- A consulta de máquinas livres carrega em memória as máquinas ativas e livres do tipo. Num makerspace são poucas.
