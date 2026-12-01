# Validação realizada

Ambiente inicial: Windows x64, .NET SDK 10.0.113, MSVC 19.44 e Windows SDK 10.0.26100.

| Verificação | Resultado |
|---|---|
| Compilação .NET Release | Passou, sem avisos |
| Testes de protocolo/autoridade/lobby/ponte/aplicativo | 16 passaram, incluindo cinco conexões TCP, diagnóstico, pacote adulterado e validação do endereço da sala |
| Compilação DLL C++20 x64 | Passou |
| CTest de filas, limites, concorrência e thread | Passou |
| Adaptador Lua 5.2 com objetos de fronteira próprios | 13 casos, incluindo privacidade, troca de mão, eliminação, ações e saldo do pote durante o pagamento |
| Codec JSON Lua próprio | 5 passaram |
| Proteção Lua antes da inicialização original | 8 passaram, incluindo sinal expirado, ausente, inválido ou de outra sessão |
| Aplicativo Windows independente do SDK | Publicado e aberto com runtime .NET incorporado |
| Instalação automática de ferramentas | Download com SHA-256 verificado, extração e instalação no jogo passaram |
| Exportação de diagnóstico pela interface | ZIP salvo e selecionado no Explorer; três arquivos permitidos |
| Lobby pela interface e convidado TCP | Dois lugares prontos, três bots e abertura pela Steam passaram |
| Abertura multiplayer com proteção antecipada | Menu alcançado; hash e timestamp de persistent.prop permaneceram iguais |
| Fingerprint do executável instalado | Confere com o perfil |
| Bootstrap compilado e thread Lua no jogo | Passou |
| Universal-Modder scan | Executado, relatório privado em `.local/` |
| REA/Ghidra num PE nativo de verificação | Passou; ver manifesto de ferramentas |
| REA/Ghidra no jogo completo | Concluído após ampliar o limite inicial |
| Leitura e aplicação de ação em partida real | Call: stack 10000 → 9800, contribuição 200 e turno avançou |
| Mão completa no motor original com convidado TCP sem janela | Passou: preflop até resultado, pote 0, total 50000 fichas |
| Revalidação da 0.2.0-preview.4 após corrigir preferências ausentes | Play Game abriu uma mesa, oito ações foram aceitas e a mão terminou com pote 0 e 50000 fichas |
| Entrada pelo botão nativo do anfitrião | Call aceito pelo runtime e rodada avançou |
| Réplica visual, executada em seguida na mesma máquina | Heavy identificado, duas cartas próprias, cinco comunitárias e fichas corretas |
| Réplica e entradas nativas do convidado na 0.2.0-preview.4 | Uma janela real recebeu estados de teste por TCP, exibiu a mesa e enviou Call, Bet, Check e Fold |
| All-in e pote paralelo com cinco lugares controlados | Cinco all-ins aceitos, pote principal de 49000, paralelo de 400, devolução de 600 e três eliminações |
| Desconexão durante uma aposta | Fold aceito pelo motor na mão atual e check do bot no mesmo lugar na mão seguinte |
| Empate e desconexão sem aposta a cobrir | Check automático aceito. O motor devolveu 200 fichas a cada um dos cinco lugares no empate |
| Histórico e resultado dos potes na 0.2.0-preview.6 | A réplica real recebeu as cinco ações de uma vez e mostrou os potes de 49000 e 400 e seus vencedores |
| Persistência e privacidade na 0.2.0-preview.7 | Três arquivos solo preservados e 1252 pares TCP examinados em uma mão do jogo original |
| Final de torneio na 0.2.0-preview.8 | O motor confirmou um campeão e quatro eliminações. Uma réplica separada mostrou o campeão, os eliminados e o pote pago |
| Instalação, remoção e reinstalação | Passaram; arquivo alterado recusado e originais preservados |
| Atualização do ZIP público no Windows | Prévia 8 instalada e atualizada para a prévia 9. A integração carregou no jogo. A remoção preservou 21 arquivos originais |
| Abertura automática da pasta selecionada | A prévia 10 abriu a cópia selecionada pelo aplicativo. O botão de abertura manteve o mesmo processo |
| Réplica de convidado nos cinco lugares | Cada lugar enviou duas jogadas pelos botões do jogo e recebeu a mão privada correta em duas distribuições |
| Encerramento forçado do auxiliar | O anfitrião encerrou a sessão ao expirar o sinal local e removeu os arquivos temporários com cartas. O convidado auxiliar limpou sua visão |
| Conquistas Steam após vitória multiplayer | O lugar original foi campeão. A leitura de 20 conquistas na conta conectada mostrou estados e datas iguais antes e depois |
| Mão pelo endereço selecionado | O jogo do anfitrião e um convidado TCP no WSL2 concluíram uma mão pela interface virtual do Windows |
| Resultado público nos dois diagnósticos | O bridge local exportou o mesmo número de mão, pote, fichas, eliminações, ações e vencedores dos dois lados |
| Mão completa entre duas máquinas | Pendente |
| Testes Radmin/Tailscale em duas máquinas | Pendentes |

Os testes cobrem frames fragmentados/truncados/grandes, incompatibilidade de build/protocolo,
disputa simultânea de lugar, prontidão e autoridade do anfitrião, replay e consumo único do
turno, apostas inválidas e projeção privada. Testes Lua cobrem a conversão da aposta para a
API do engine e cartas de jogadores que deram fold.

A prévia 0.2.0-preview.3 testa a recusa de uma jogada pelo motor Lua, a nova tentativa no
mesmo turno, o encerramento em caso de falha durante a aplicação e a indicação de bot
nas réplicas depois que um convidado se desconecta. Esses cenários usam runtimes locais
e TCP. O [teste em dois PCs](https://github.com/banalanaja/poker-night-multiplayer/issues/3)
acompanha o aceite no jogo real.

Na prévia 0.2.0-preview.4, o jogo abriu a mesa com as preferências padrão e iniciou uma
sessão com contadores em memória. O teste de regressão Lua cobre opções de baralho e
feltro ausentes ou inválidas, e verifica que as alterações do mod ficam na sessão.
O [registro da mão](evidence/preview4-local-hand.json) documenta o percurso de **Play Game**
ao resultado em uma instância real. Os dois lugares enviaram ações por IPC e TCP, e o
convidado auxiliar recebeu a própria mão.

Uma [segunda mão na mesma versão](evidence/preview4-original-seat-bot.json) usou Max como
anfitrião e Tycho como convidado TCP auxiliar. O lugar original registrou cinco ações
do bot e a mão terminou com pote 0 e 50000 fichas.

O [teste da réplica na 0.2.0-preview.4](evidence/preview4-guest-controls.json) usou uma janela
real no papel de convidado e estados de mesa controlados no anfitrião auxiliar. A janela
exibiu duas cartas próprias, até cinco comunitárias e as revelações autorizadas no showdown.
Os botões nativos enviaram quatro ações pelo TCP. O botão Check usa o comando `call`
quando o valor a pagar é zero. Com o turno encerrado, um clique nessa área ficou sem efeito.

Na [transição para a segunda mão](evidence/preview5-guest-hand-transition.json), a prévia
anterior ainda mostrava as faces antigas depois que o convidado recebeu a mão vazia.
O mesmo teste na 0.2.0-preview.5 mostrou a mesa sem cartas privadas durante a distribuição
e exibiu as duas novas cartas no preflop. A janela também enviou Call na primeira mão e
Check na segunda.

Na tentativa de executar as duas cópias locais simultaneamente, a segunda execução encerrou
com código 0 antes de abrir a janela. A partida com os dois jogos continua em aberto.

Na 0.2.0-preview.5, os cinco lugares enviaram ações válidas ao motor em uma mesa com um
jogo aberto e quatro convidados TCP auxiliares. Na [mão de all-in](evidence/preview5-native-allin-sidepot.json),
a interface nativa exibiu o pote paralelo. A mão terminou com três eliminações, pote zero
e 50000 fichas.

No [teste de desconexão](evidence/preview5-native-disconnect.json), Max caiu quando
precisava cobrir 200 fichas. O motor aceitou o fold automático e encerrou a mão. Na mão
seguinte, o lugar foi liberado e o bot nativo executou um check.

O [teste de empate](evidence/preview5-native-tie.json) fixou a distribuição apenas na
cópia de teste. O motor original avaliou as mãos e dividiu o pote de 1000 em cinco partes
de 200. Max desconectou no flop sem uma aposta a cobrir, e o motor aceitou o check
automático. O cenário confirma o cálculo e o pagamento no anfitrião.

O [teste de resultados da 0.2.0-preview.6](evidence/preview6-native-pot-results.json) usou
duas execuções separadas do jogo. O anfitrião concluiu duas mãos com cinco lugares
controlados. A janela do convidado recebeu o estado final da segunda mão pelo TCP e
exibiu os potes pagos, as fichas finais, os vencedores e as cartas comunitárias.
Os estados observados durante o pagamento somaram 50000 fichas, incluindo o saldo do pote.
A reprodução ignorou os estados intermediários, e o teste automatizado verifica também
a ordem e os tipos das ações recebidas.

O [teste de privacidade da 0.2.0-preview.7](evidence/preview7-native-privacy.json) acompanhou
uma mão no motor original com quatro convidados auxiliares. Os três arquivos do perfil
solo mantiveram seus hashes e datas. O perfil de teste inicialmente vazio ganhou apenas
as preferências nativas de inicialização. Não surgiu arquivo de progresso.
Um convidado teve seus campos TCP verificados do início ao fim, sem armazenar valores
de cartas no registro. Os cinco auxiliares removeram seus estados com cartas ao encerrar.
Os dois ZIPs exportados após a sessão conservaram o turno 20 e a etapa `complete`.
O teste em dois PCs segue em aberto. A leitura do perfil Steam foi acrescentada na prévia 11.

O [teste de encerramento de torneio](evidence/preview8-native-tournament-end.json) usou
o motor original e quatro convidados auxiliares. Cinco all-ins terminaram com o lugar
Player campeão, 50000 fichas e quatro eliminações. Em uma execução separada, a janela
do convidado mostrou o resultado pela réplica TCP. Também conferimos com estados de
teste a indicação de eliminação de Max e Tycho e a remoção dos dois da mesa na próxima
distribuição.

Na preparação da 0.2.0-preview.9, duas mãos foram concluídas no motor original com
quatro convidados auxiliares. A segunda terminou com duas eliminações e o pote zerado.
Não vimos uma janela de recompensa na transição entre as mãos. O hash do log local
`stats_log.txt` da Steam permaneceu igual durante as duas mãos. O teste Lua exercitou
diretamente o bloqueio das ofertas, das tentativas de desbloqueio e das chamadas Lua
de conquista. A prévia 11 conferiu as conquistas na conta conectada.

O [teste do pacote distribuído](evidence/preview9-package-lifecycle.json) usou os ZIPs
públicos das prévias 8 e 9 e comparou os hashes com os do GitHub. O aplicativo Windows
instalou a prévia 8, baixou a ferramenta de instalação e atualizou a mesma cópia para a
prévia 9. Com a Steam aberta, o executável da cópia foi iniciado diretamente e carregou
a integração como anfitrião de uma sala local com um convidado auxiliar TCP. A remoção
pela interface apagou somente os dois arquivos do mod e o manifesto. Os hashes e as
datas de modificação dos 21 arquivos originais foram conferidos após cada etapa.

O [teste de abertura da prévia 10](evidence/preview10-selected-game-launch.json) usou
uma cópia compatível fora da biblioteca Steam. A abertura automática começou quando
um convidado auxiliar entrou na sala do aplicativo. O processo veio da pasta
selecionada e carregou a integração da sessão. Clicar em **Abrir jogo** novamente
manteve a mesma instância. A seleção da instalação registrada pela Steam também
é coberta por teste automatizado.

O [teste dos cinco lugares como convidado](evidence/preview10-guest-seat-matrix.json)
usou a prévia 10 e uma janela do jogo original por execução. Max, Strong Bad, Heavy,
Tycho e o lugar original enviaram dois cliques de call/check cada ao anfitrião
auxiliar por TCP. Todos receberam a mão privada esperada no preflop, cinco cartas
comunitárias e duas mãos reveladas no resultado. Na distribuição seguinte a visão
do convidado ficou sem cartas até receber a nova mão. Nenhum erro de réplica foi
observado. O anfitrião enviou estados de teste e não abriu uma janela do jogo.

O [teste de encerramento forçado](evidence/preview11-forced-stop.json) interrompeu o
auxiliar do anfitrião durante o preflop no motor original. O jogo permaneceu aberto,
registrou o fim da sessão ao expirar o sinal e parou de publicar estados. Os arquivos
temporários com cartas do anfitrião e a visão do convidado auxiliar foram removidos.
A inicialização solo após uma sessão expirada foi exercitada no teste Lua.

O [teste do perfil Steam](evidence/preview11-steam-achievements.json) usou uma cópia
compatível do jogo com a Steam aberta e quatro convidados auxiliares. O processo
do jogo carregou a biblioteca da Steam e o overlay. O lugar original venceu um
torneio com cinco all-ins aceitos. A leitura das 20 conquistas via Steamworks antes
e depois do torneio retornou estados e datas iguais, e a conquista de primeira
vitória permaneceu bloqueada. Uma segunda leitura após o fechamento confirmou os
resultados. Os três arquivos do perfil solo registrado conservaram seus hashes e
datas. A API de inventário da Steam retornou erro nas duas consultas, portanto o
estado de recompensas na plataforma continua sem verificação.

O [teste de rede da prévia 12](evidence/preview12-wsl-network-hand.json) abriu uma
sala pelo aplicativo no IPv4 da interface virtual do WSL2. O Windows confirmou
um único endereço de escuta, e a mesma porta não aceitou conexão por
`127.0.0.1`. Um convidado auxiliar no Ubuntu alcançou a sala, recebeu sua visão
privada e teve cinco jogadas aceitas na mão. O anfitrião jogou pelos botões
nativos. O convidado recebeu o resultado com o pote zerado. O teste executou
uma janela do jogo em um único computador físico, sem Radmin VPN ou Tailscale.

O contexto restrito inicialmente impediu abrir sockets; o teste TCP passou quando executado
com permissão de rede/processo. Isso é uma restrição do ambiente de teste, não uma falha do mod.

Não houve patch do executável. O instalador adiciona seu próprio descritor e pacote;
os originais permanecem intactos. O cache usa extensão `.bin` para não registrar recursos
extras quando o projeto está dentro da pasta do jogo. A ponte TCP foi testada com dois
runtimes de arquivos isolados; esse teste usa estados próprios e não comprova uma mão real.
Não usar esses resultados para anunciar compatibilidade multiplayer antes dos testes reais pendentes.

`evidence/runtime-tcp-hand.json` registra a conclusão de uma mão real com dois lugares
controlados, bots nos restantes e ações chegando por TCP. O convidado nesse teste foi o
aplicativo auxiliar, sem outra janela do jogo. Isso comprova o caminho da autoridade e
resolução original, mas não substitui M1 com dois jogadores e duas réplicas visuais.

`evidence/desktop-hand.json` registra outra mão completa no motor original, com anfitrião
no aplicativo Windows e convidado TCP sem janela. O showdown revelou três lugares,
o pote terminou em zero e o total permaneceu em 50000 fichas. A saída do jogo encerrou
a sala. Isso ainda não valida duas réplicas visuais simultâneas nem duas máquinas.

`evidence/bootstrap-persistence.json` registra uma abertura posterior pela Steam até o
menu com a proteção antecipada do arquivo solo. O teste compara hash e timestamp;
não inclui o arquivo nem seus valores. Os três testes Lua adicionais verificam que a
proteção fica inativa no modo solo e após encerrar uma sessão.

Os testes do ZIP inserem cartas, baralho, sementes, nomes e mensagens privadas artificiais
nos arquivos locais e verificam a ausência desses dados em todas as entradas exportadas.
As evidências não certificam todos os personagens, eliminações ou isolamento completo
da progressão. O modo espectador solo não pode autorizar cartas ocultas durante apostas.

O campo `completedHand` da prévia 13 permite comparar o resultado público final do
anfitrião e do convidado sem compartilhar cartas privadas. O teste correspondente
confirma que uma nova sessão elimina o resultado anterior.
