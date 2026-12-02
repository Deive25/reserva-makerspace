# 0013. Modo demonstração: contas compartilhadas, redefinição e limite de tentativas

Status: aceita · Incremento 1.11 · 2026-12-01

## Contexto
No link público, um recrutador precisa ver os três papéis (Usuário, Equipe e Coordenação) em poucos minutos, sem criar conta nem pedir senha. O C1 tem um parque só: as máquinas, a agenda e as pessoas são as mesmas para todo visitante. Três perguntas apareceram:
- Como o visitante entra em cada papel sem uma senha publicada?
- Como um visitante não estraga a demonstração do próximo?
- Como proteger as rotas de entrada de abuso, item pendente desde o 1.2?

## Decisão
**Uma chave só, `Demo:Ativa`**, falsa por padrão e ligada só no Render. Ligada, ela faz quatro coisas juntas, para nunca ficarem ligadas pela metade (a rota de demonstração num banco que nunca é limpo, por exemplo).

1. **Redefine o banco a cada subida** (escolha do Arthur).
   - **Como:** depois das migrações, numa transação, um `TRUNCATE ... RESTART IDENTITY CASCADE` limpa todas as tabelas do esquema `public`, menos a `__EFMigrationsHistory`. A lista vem do catálogo do banco, então uma tabela nova entra na limpeza sem mexer no código. Em seguida entram os dados de exemplo (ADR 0004), com as datas contadas a partir do agora.
   - **Por que na subida:** a API dorme depois de 15 min sem uso, e quem a acorda é uma visita nova. Assim, cada visita começa com o parque arrumado. Uma tarefa agendada poderia nunca rodar com a API dormindo.
2. **Cria a Ana, o Beto e a Carla sem senha.** Ninguém entra nessas contas digitando senha. A produção não precisa da `EXEMPLO_SENHA`, e a subida economiza três cálculos de *hash* de senha a 0,1 CPU.
3. **Abre o `POST /auth/demo`.** O corpo é `{ "papel": "Usuario" }` (ou `Equipe`, ou `Coordenacao`).
   - A resposta é a mesma do login, com o token emitido pelo mesmo emissor, para a conta de exemplo daquele papel. Assim, a demonstração passa pelas mesmas regras e permissões de uma conta real, e não é um sistema paralelo.
   - Sem o modo, a rota responde 404. Um filtro roda antes da validação do corpo, para nem um corpo inválido revelar que ela existe.
   - No Web, a tela de entrada mostra "Demonstração, sem senha", com três botões, só quando o Web tem `Demo:Ativa`. A sessão fica no `sessionStorage`, uma por aba, então dá para abrir a Ana numa aba e a Carla em outra.
4. **Trava o papel das três contas** (escolha do Arthur). `PUT /usuarios/{id}/papel` numa delas responde 422: "As contas de demonstração não mudam de papel." Sem a trava, a Carla demo poderia rebaixar o Beto, e a Equipe sumiria para os outros visitantes até a API dormir. As outras mudanças, como desativar uma máquina ou revogar um treinamento, ficam livres: são o que o recrutador quer experimentar, e a redefinição as desfaz.

**Limite de tentativas, em todo ambiente.** O `RateLimiter` que já vem no ASP.NET Core aplica uma janela fixa por IP, de 10 pedidos por minuto (`LimiteDeTentativas:PorMinuto`), somando `POST /auth/login`, `/auth/cadastro` e `/auth/demo`. Acima disso:
- a resposta é 429, com `Retry-After`, em ProblemDetails, com o título "Muitas tentativas";
- o log registra o IP, para conferir uma vez, em produção, que é o do visitante e não o do proxy (ADR 0012).

O middleware vem depois do CORS, para o 429 levar os cabeçalhos e o navegador conseguir mostrar o erro. O limite fica na memória porque há uma instância só.

**Uma reserva para hoje nos dados de exemplo:** o Beto, na Impressora FDM 2, das 8h às 20h, como demanda do parque. Sem ela, o "Hoje no parque" do painel (ADR 0011) ficaria vazio na demonstração. Como os exemplos só entram num banco sem reservas, o Compose não muda.

## Alternativas consideradas
- **A senha de demonstração escrita na tela:** quase nenhum código novo, mas a senha ficaria no repositório e no site, e o visitante teria de digitar e-mail e senha.
- **Um parque por visitante, como a conta temporária do J1:** ninguém atrapalharia ninguém, mas toda a API teria de separar os dados por parque, o que a spec deixou fora do escopo.
- **Nunca redefinir:** as reservas de exemplo ficariam no passado em poucos dias, e o painel e a agenda iriam se esvaziando, com o que os visitantes deixaram para trás.
- **Redefinir sem a trava:** menos código, mas um visitante poderia desmontar os papéis dos outros.
- **Apagar e recriar o banco:** exige ser dono do banco no Neon e refaz todas as migrações a cada subida.
- **Um limite distribuído (Redis):** só faz sentido com mais de uma instância da API.

## Consequências
- Cada visita começa do mesmo parque, e o recrutador entra em qualquer papel com um clique.
- **Pior:** enquanto a API está acordada, os visitantes dividem os dados: um pode desativar uma máquina, e o outro a vê desativada até a API dormir.
- **Pior:** tudo o que é criado na demonstração se perde na próxima subida. O link público é uma vitrine, e não um lugar para uso real.
- **Pior:** `Demo:Ativa` apagaria qualquer banco em que fosse ligada. A chave nasce falsa, nenhum `appsettings` da API a liga, o `.env.example` avisa que ela nunca vai no Compose, e um teste confere que, sem ela, a subida não redefine nada.
- O limite na memória zera quando a API reinicia, e o limite vale também no desenvolvimento. Os testes de integração usam um limite alto, e os testes do limite, um limite baixo.
