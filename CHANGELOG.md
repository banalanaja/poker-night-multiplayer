# Mudanças por versão
## 0.2.0-preview.14

- Remove a cópia automática de manifesto legado a partir de `mod-project\.local`.
- Mostra a causa específica quando a instalação está ausente, desatualizada ou com hash divergente.
- Revalida a instalação ao trocar a pasta e impede a entrada na sala enquanto a instalação é inválida.
- Adiciona testes para manifesto antigo e arquivo do mod alterado.
## 0.2.0-preview.13

- Os diagnósticos guardam o resultado da última mão concluída até o início de uma nova sessão. Os dois jogadores podem comparar fichas, potes e lugares vencedores.

## 0.2.0-preview.12

- O anfitrião escuta apenas no endereço escolhido pela interface. A lista é atualizada ao abrir e o aplicativo informa se o endereço deixou de estar disponível.

## 0.2.0-preview.11

- O jogo bloqueia novas jogadas e remove o estado temporário da mesa se o aplicativo parar de responder.
- Uma sessão abandonada permite voltar ao solo ao abrir o jogo novamente, após o sinal da sala expirar.

## 0.2.0-preview.10

- A abertura do jogo respeita a pasta selecionada para a sessão multiplayer.

## 0.2.0-preview.9

- A sessão multiplayer desativa ofertas de itens e janelas de recompensa do torneio solo.

## 0.2.0-preview.8

- A réplica mostra a indicação nativa de eliminação e retira o personagem da mesa na próxima distribuição.
- A mesa identifica o campeão do torneio e fica aberta no resultado, com as apostas desativadas.

## 0.2.0-preview.7

- A ponte TCP valida as revelações contra a mão do jogador e esconde as cartas durante o início da distribuição.
- Ao encerrar a sessão, os arquivos de comunicação com cartas são removidos. O diagnóstico conserva apenas os números e a etapa da mesa.
- A inicialização multiplayer impede a criação de um arquivo de progresso solo quando ele ainda não existe.

## 0.2.0-preview.6

- A réplica mantém um histórico das ações da mão para animar jogadas que chegaram entre duas leituras do jogo.
- Ações de bet, raise e all-in usam os rótulos da mesa original.
- A réplica mostra os valores dos potes resolvidos e identifica seus vencedores. As fichas já entregues deixam de aparecer no valor do pote.
- A atualização dos arquivos de comunicação aguarda o bloqueio temporário do leitor Lua no Windows.

## 0.2.0-preview.5

- A réplica esconde as cartas privadas da mão anterior ao receber uma nova distribuição. O convidado vê as faces quando as duas novas cartas chegam.

## 0.2.0-preview.4

- O multiplayer usa os valores padrão quando faltam preferências válidas de baralho ou feltro. Uma preferência de baralho ausente podia interromper a passagem para a mesa.
- A sessão apresenta um torneio novo ao motor e mantém as alterações de progressão em memória.
- O diagnóstico distingue falhas ao abrir a mesa pelo menu.

## 0.2.0-preview.3

- O turno volta a aceitar entrada quando o jogo recusa a ação antes de alterar a mesa. Uma falha durante a aplicação da ação encerra a sala.
- Os convidados passam a ver a indicação de bot quando um lugar desconectado é liberado para a mão seguinte.
- A proteção de cartas ocultas também cobre distribuição e turnos de aposta com sinalizadores de revelação ainda ativos no motor.
- A compilação no GitHub executa os testes Lua 5.2 e disponibiliza o ZIP Windows x64 com o arquivo SHA-256.

Requer a build Steam `25257439` em todos os participantes. O [teste em dois PCs](https://github.com/banalanaja/poker-night-multiplayer/issues/3)
segue pendente.

## 0.2.0-preview.2

- Aplicativo Windows com instalação assistida, lobby, abertura pela Steam e exportação de diagnóstico.
- Uma mão no motor original com convidado TCP sem janela e verificação separada da réplica visual.

[Versões publicadas](https://github.com/banalanaja/poker-night-multiplayer/releases)
