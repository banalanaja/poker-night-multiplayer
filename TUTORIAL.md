# Tutorial de uso

Este tutorial explica como instalar e usar o **Poker Night Multiplayer** com o pacote Windows de testes.
A versão atual é uma prévia. A validação de uma partida com dois computadores Windows ainda está pendente, então use o pacote para testes e registre qualquer resultado no GitHub.

## O que cada pessoa precisa

- Uma instalação própria de **Poker Night at the Inventory Remastered** pela Steam.
- O mesmo pacote do mod em todos os computadores.
- Windows x64.
- Uma conexão LAN, Radmin VPN ou Tailscale entre os computadores.
- A Steam aberta quando o jogo for iniciado fora da biblioteca padrão.

O pacote não inclui o jogo, arquivos originais, saves ou scripts extraídos. Cada participante gera os arquivos necessários a partir da própria instalação.

## 1. Baixar e instalar

1. Baixe o [pacote Windows da versão de testes](https://github.com/banalanaja/poker-night-multiplayer/releases/tag/v0.2.0-preview.14).
2. Extraia o ZIP inteiro em uma pasta fora do diretório do jogo.
3. Abra `PokerNightMultiplayer.exe`.
4. Confira a pasta detectada do jogo. Use **Escolher pasta** se ela estiver incorreta.
5. Com o jogo fechado, clique em **Instalar / atualizar mod**.
6. Aguarde a conclusão. O aplicativo baixa a versão fixa do TTG Tools e verifica o SHA-256 antes de gerar os scripts locais.

Não é necessário instalar .NET, Visual Studio, SDK ou ferramentas de desenvolvimento para usar o pacote publicado.

## 2. Conectar os computadores

Escolham uma das opções abaixo.

- Na mesma rede local, usem o endereço IPv4 da interface LAN.
- No Radmin VPN, entrem na mesma rede e usem o IPv4 exibido pelo Radmin.
- No Tailscale, confirmem que os dois computadores aparecem como conectados e usem o IPv4 do Tailscale.

No computador anfitrião, abra a lista de endereços depois de conectar a VPN para atualizá-la. Escolha o endereço da interface que o convidado consegue alcançar. Use `127.0.0.1` somente para testes no mesmo computador.

A porta padrão é TCP `27841`. Se o Windows solicitar acesso à rede, permita o aplicativo na rede usada pela LAN ou VPN. Não é necessário desativar o firewall nem configurar o roteador quando a conexão for feita por LAN ou VPN.

## 3. Criar a sala

No computador anfitrião:

1. Abra o aplicativo e escolha **Criar sala**.
2. Informe o nome do jogador.
3. Escolha um personagem disponível.
4. Selecione o endereço IPv4 da LAN, Radmin VPN ou Tailscale.
5. Escolha o total de lugares, entre 2 e 5.
6. Clique em **Criar sala**.
7. Clique em **Copiar endereço** e envie o endereço ao convidado.

O personagem escolhido fica reservado para essa sala. Os lugares que não forem ocupados por pessoas usam bots.

## 4. Entrar na sala

No computador convidado:

1. Abra a mesma versão do aplicativo.
2. Escolha **Entrar na sala**.
3. Cole o endereço enviado pelo anfitrião.
4. Escolha outro personagem.
5. Clique em **Entrar e ficar pronto**.

Quando todos estiverem prontos, o aplicativo abre o jogo na instalação selecionada. Mantenham o aplicativo aberto durante a partida. No jogo, escolha **Clique para começar → Play Game**.

## 5. Jogar

O anfitrião controla o avanço da mesa e os convidados recebem a própria visão privada. Façam as ações quando for a vez do personagem indicado. A mesa compartilhada mostra as cartas comunitárias, os potes e os jogadores eliminados.

Quando houver potes paralelos, **P1** identifica o pote principal e **P2** em diante identificam os potes paralelos. Os mesmos identificadores aparecem junto aos vencedores. Quando restar um jogador, a mesa marca o campeão e mantém o resultado visível até o encerramento da sessão.

## 6. Registrar um resultado ou erro

Se a tela disser **Clique em Instalar / atualizar mod antes de abrir a sala**, a validação
local encontrou um problema na instalação. Isso pode acontecer quando o manifesto pertence a
uma versão anterior, quando a pasta escolhida mudou ou quando um arquivo do mod foi alterado.
Clique em **Instalar / atualizar mod** e siga a mensagem exibida. Se o instalador disser que
há uma instalação anterior ou um arquivo alterado, feche o jogo, não force a substituição e
exporte o diagnóstico. O instalador preserva os arquivos enquanto a propriedade deles não
estiver comprovada.

Depois de uma mão concluída, cada participante deve clicar em **Exportar diagnóstico** antes de iniciar outra sessão. Compare os ZIPs do anfitrião e do convidado quando estiver validando uma partida.

Se algo falhar, exporte o diagnóstico em cada computador afetado e abra um [relato de teste no GitHub](https://github.com/banalanaja/poker-night-multiplayer/issues/new?template=playtest.yml). Informe:

- quem era o anfitrião;
- quais personagens foram escolhidos;
- se a conexão usava LAN, Radmin VPN ou Tailscale;
- em qual etapa ocorreu o problema;
- se o jogo chegou a mostrar a mesa ou o resultado.

O diagnóstico inclui versão, hash do executável, eventos, erros estruturados e números de mão e turno. Ele exclui cartas privadas, baralho, sementes, saves, nomes, IPs, caminhos pessoais e logs brutos. O campo `completedHand` registra o resultado público da mão, incluindo fichas, eliminações, potes e vencedores.

## 7. Encerrar ou remover

Para encerrar uma partida, use **Encerrar sessão**, feche o jogo e depois feche o aplicativo. Se o aplicativo for interrompido, a sessão local expira após cerca de 15 segundos.

Para remover o mod:

1. Feche o jogo.
2. Abra o aplicativo.
3. Clique em **Remover mod**.
4. Aguarde a confirmação.

A remoção verifica os hashes dos arquivos instalados e apaga somente os dois arquivos do mod. Os arquivos originais da instalação Steam são preservados.

## Limitações da prévia

A primeira alpha ainda depende de uma mão completa com dois jogos abertos em computadores Windows distintos. A validação com dois computadores, Radmin VPN, Tailscale, animações simultâneas, cinco jogadores humanos e recompensas do inventário Steam continua em andamento.

Para detalhes técnicos, consulte o [guia de testes](docs/JOGAR.md), a [documentação de diagnósticos](docs/DIAGNOSTICS.md) e o [roadmap](docs/ROADMAP.md).
