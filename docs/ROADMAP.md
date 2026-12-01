# Marcos

## M0 — Projeto e investigação

- [x] Repositório de código separado da instalação original.
- [x] Ferramentas locais com versões, origem e integridade registradas.
- [x] Identificar build, formato Lua e interfaces de cartas/turnos/apostas/IA.
- [x] Compilar .NET e C++; testar protocolo, lobby TCP e adaptador Lua isolado.
- [x] Bootstrap e thread Lua verificados dentro do jogo.
- [x] Demonstrar leitura de mesa e uma ação real, sem duplicação.

## M1 — Duas pessoas jogando

[Teste em dois PCs](https://github.com/banalanaja/poker-night-multiplayer/issues/3)

- [x] Implementar transporte TCP e IPC tipado ao motor original, na thread Lua.
- [x] Substituir decisões de IA nos lugares ocupados; Heavy validado por TCP no motor real.
- [x] Suspender o torneio local dos convidados na implementação Lua.
- [x] Implementar réplica da mesa, cartas privadas, HUD e entradas locais.
- [x] Exercitar a réplica e os botões nativos do convidado com estados de teste por TCP.
- [ ] Validar todos esses caminhos entre duas instâncias reais.
- [x] Verificar por hash e data que uma mão multiplayer preserva os arquivos solo locais.
- [x] Conferir [conquistas no perfil Steam](evidence/preview11-steam-achievements.json) antes e depois de uma vitória multiplayer local com o lugar original.
- [ ] Isolar saves, conquistas, recompensas e logs de cartas.
- [ ] Completar uma mão entre duas máquinas; documentar evidência.

## M2 — Cinco lugares

[Validação de personagens e situações de torneio](https://github.com/banalanaja/poker-night-multiplayer/issues/1)

- [ ] Validar qualquer personagem e até cinco humanos.
- [x] Confirmar jogadas dos cinco lugares no motor original com quatro convidados TCP auxiliares.
- [x] Exercitar [os cinco lugares como convidado](evidence/preview10-guest-seat-matrix.json) no motor original com estados de teste por TCP, em execuções separadas.
- [x] Adaptar bot para o lugar original quando livre e confirmar suas ações em uma mão no jogo real.
- [x] Enviar histórico de ações e resultados dos potes, com exibição verificada em uma réplica real separada.
- [x] Exibir eliminações e o campeão no resultado, verificados em uma réplica real separada.
- [ ] Validar as animações e os resultados com anfitrião e convidado simultâneos.
- [x] Testar all-in, potes paralelos e eliminação no motor original.
- [x] Confirmar empate e o comportamento após desconexão com e sem aposta a cobrir no motor original.

## M3 — Distribuição da alpha

[Critérios de distribuição e validação por VPN](https://github.com/banalanaja/poker-night-multiplayer/issues/2)

- [x] Instalação e desinstalação reversíveis verificadas; recusa de hash alterado também testada.
- [x] Exercitar [instalação, atualização, abertura local e remoção](evidence/preview9-package-lifecycle.json) com os ZIPs públicos em uma cópia Windows compatível.
- [x] Conferir [uma mão pelo IPv4 selecionado](evidence/preview12-wsl-network-hand.json) entre um anfitrião Windows e um convidado auxiliar no WSL2.
- [ ] Validar duas máquinas por Radmin VPN e Tailscale.
- [x] Verificar campos de cartas em mensagens TCP locais, lógicas da réplica e diagnóstico exportado.
- [x] Comparar o resultado público final em diagnósticos do anfitrião e do convidado, sem exportar cartas privadas.
- [ ] Revalidar a exclusão de cartas nos pacotes, na réplica e nos logs durante uma partida em dois PCs.
- [ ] Publicar pacote de alpha somente após M1 e validação relevante de M2.

Os pacotes publicados em [Releases](https://github.com/banalanaja/poker-night-multiplayer/releases)
são prévias para teste. O aceite de M1 exige o jogo aberto e jogadas dos dois participantes.
