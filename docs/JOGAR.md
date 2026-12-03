# Jogar com um amigo

Esta é uma **prévia de testes**. Uma partida com dois jogos abertos em computadores
distintos ainda aguarda validação. Use a mesma versão do mod nos dois computadores.

## Instalar

1. Cada pessoa precisa ter o jogo na Steam, na build suportada.
2. Baixe o ZIP Windows da versão de teste e extraia a pasta inteira, preferencialmente
   fora da pasta do jogo. Abra `PokerNightMultiplayer.exe`.
3. A pasta do jogo é detectada automaticamente. Se necessário, use **Escolher pasta**.
4. Com o jogo fechado, clique em **Instalar / atualizar mod** e aguarde.

O aplicativo não exige SDK, terminal, Visual Studio nem instalação separada do .NET.
Na primeira instalação ele baixa a versão fixa do TTG Tools e verifica seu SHA-256.
Os scripts necessários são gerados a partir da instalação de cada participante.
Não envie os pacotes gerados ou os arquivos do jogo ao seu amigo.

## Criar e entrar

1. Conectem os dois computadores à mesma rede Radmin VPN ou Tailscale, ou usem LAN.
2. O anfitrião escolhe **Criar sala**, seu nome, personagem, endereço IPv4 da VPN ou LAN
   e total de pessoas. A sala escuta nesse endereço. Abra a lista de endereços após
   conectar a VPN para atualizá-la. Use `127.0.0.1` apenas em testes no mesmo PC.
3. Clique em **Criar sala** e em **Copiar endereço**; envie o endereço ao amigo.
4. O amigo escolhe **Entrar na sala**, cola o endereço e escolhe outro personagem.
5. O amigo clica em **Entrar e ficar pronto**. Quando todos estiverem prontos, o aplicativo
   abre o jogo na pasta selecionada. Deixe a Steam aberta se estiver usando uma cópia
   compatível fora da biblioteca. No jogo, escolha **Clique para começar → Play Game**.

Mantenham o aplicativo aberto. Lugares restantes usam bots. A porta padrão é TCP 27841;
se o Windows pedir acesso à rede, permitam o aplicativo na rede usada pela VPN/LAN.
Não é necessário desativar o firewall. Sem VPN, o mod não configura roteador/NAT.

No resultado, a mesa do convidado mostra os potes resolvidos. **P1** indica o pote
principal e **P2** em diante indicam os potes paralelos. Os mesmos números aparecem
junto aos nomes dos vencedores de cada pote.

Quando resta um jogador, a mesa marca o campeão e mantém o resultado visível. Todos
podem consultar a mesa antes de fechar o jogo e encerrar a sala no aplicativo.

## Se algo falhar

Se a tela disser que é preciso instalar o mod mesmo depois de uma instalação anterior,
isso significa que a validação encontrou um manifesto antigo, uma pasta diferente ou um
dos dois arquivos do mod com hash diferente. A mensagem aparece antes da conexão com a sala.
Clique em **Instalar / atualizar mod** e leia o resultado exibido. Se aparecer que há uma
instalação anterior ou arquivo alterado, não force a substituição. Feche o jogo, exporte o
diagnóstico e anexe o ZIP ao relato de teste. O instalador preserva os arquivos quando não
consegue provar que eles pertencem à instalação registrada.

Se o aplicativo for interrompido, o jogo encerra a sessão local após cerca de 15
segundos. Feche o jogo antes de criar outra sala ou de voltar ao modo solo.

Em **cada computador que apresentou problema**, clique em **Exportar diagnóstico**.
Salve o ZIP e anexe os diagnósticos ao [relato no GitHub](https://github.com/banalanaja/poker-night-multiplayer/issues/new?template=playtest.yml).

Descreva também o que vocês estavam fazendo, quem era anfitrião, quais personagens
escolheram e se usavam Radmin, Tailscale ou LAN. O ZIP contém versão, hash do executável,
eventos e erros estruturados, estágio da integração e números de mão/turno. Ele exclui
cartas, baralho, sementes, saves, nomes, IPs, caminhos pessoais e logs brutos.

Para registrar um teste bem-sucedido, exportem um ZIP em cada PC após o resultado
e antes de iniciar outra sessão. O campo `completedHand` permite comparar fichas,
eliminações e vencedores dos potes entre o anfitrião e o convidado.

## Encerrar ou remover

Use **Encerrar sessão** e feche o jogo. Para remover, feche o jogo e clique em
**Remover mod**. Os arquivos originais são preservados; o instalador remove apenas
os dois arquivos do mod cujos hashes correspondem ao manifesto.

Ferramenta externa: [TTG Tools 1.16.1 e código-fonte GPL-3.0](https://github.com/HeitorSpectre/TTG-Tools/releases/tag/v.1.16.1).
O download dela ocorre na máquina do usuário. O código próprio do mod é MIT.
