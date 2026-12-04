# Sausage Run 3D

> **Uma aventura em casa --- Scooby, Maria e uma casa cheia de
> aventuras!**

**Sausage Run 3D** é um jogo de aventura 3D que combina exploração,
plataforma e furtividade. O jogador controla Scooby, um cachorro que
precisa explorar os ambientes de uma casa, encontrar cinco biscoitos,
recuperar sua bolinha e levá-la de volta à própria casinha --- tudo isso
enquanto evita Maria, que patrulha a casa e pode encontrá-lo.

O cenário transforma móveis, passagens, esconderijos e objetos
cotidianos em partes importantes da aventura. Para avançar, não basta
correr: é preciso observar o ambiente, escolher o caminho, usar as
habilidades de Scooby e aproveitar os momentos em que Maria não está por
perto.

------------------------------------------------------------------------

## Sumário

-   [História](#história)
-   [Objetivo principal](#objetivo-principal)
-   [Personagens](#personagens)
-   [Mecânicas de jogo](#mecânicas-de-jogo)
-   [Controles](#controles)
-   [Fluxo de uma partida](#fluxo-de-uma-partida)
-   [Interface e áudio](#interface-e-áudio)
-   [Tecnologias utilizadas](#tecnologias-utilizadas)
-   [Como abrir o projeto](#como-abrir-o-projeto)
-   [Configuração importante do menu](#configuração-importante-do-menu)
-   [Estrutura do projeto](#estrutura-do-projeto)
-   [Estado e observações](#estado-e-observações)

------------------------------------------------------------------------

## História

Scooby vive em uma casa cheia de brinquedos, cantinhos secretos e
aventuras. Em meio aos móveis e objetos espalhados pelos cômodos, existe
uma missão especial: encontrar sua bolinha e voltar em segurança para a
casinha.

Mas Maria está por perto e pode encontrar Scooby a qualquer momento.
Enquanto ela patrulha a casa, Scooby precisa explorar com cuidado,
reunir os cinco biscoitos que liberam o acesso à bolinha e descobrir
como atravessar os obstáculos do ambiente.

A aventura mistura momentos de exploração e brincadeira com situações de
tensão: correr pode ajudar a escapar, mas também pode chamar a atenção;
agachar e esconder-se podem ser escolhas melhores; e alguns móveis podem
ser usados para construir um caminho até lugares que parecem
inacessíveis.

**A missão só termina quando Scooby consegue recuperar a bolinha e
entregá-la na casinha.**

## Objetivo principal

O objetivo central é completar o resgate da bolinha e retornar à casinha
do Scooby.

1.  **Explore a casa.** Percorra os cômodos, o corredor e os caminhos
    disponíveis.
2.  **Encontre os cinco biscoitos.** Cada biscoito coletado atualiza o
    contador da missão.
3.  **Libere a bolinha.** Ao completar `5/5` biscoitos, o bloqueio que
    protege a bolinha é desativado.
4.  **Pegue a bolinha.** Aproxime-se dela e pressione `E` quando a
    interação estiver disponível.
5.  **Volte em segurança.** Evite Maria e use os caminhos, móveis e
    esconderijos para retornar.
6.  **Entre na casinha.** Leve a bolinha até a área de entrega da
    casinha para concluir a aventura.

A rota exata pode variar conforme a cena de jogo selecionada e a
configuração do objetivo. Nos trechos que utilizam o desafio da janela,
o jogador também precisa preparar a passagem com os móveis antes de
atravessar.

## Personagens

### Scooby

É o personagem controlado pelo jogador. Scooby explora a casa, coleta os
biscoitos, recupera a bolinha e utiliza habilidades físicas para superar
obstáculos.

Suas principais habilidades são:

-   caminhar e correr;
-   pular;
-   agachar;
-   morder e movimentar determinados objetos;
-   escalar superfícies compatíveis;
-   agarrar-se a bordas e percorrê-las;
-   esconder-se dentro de baús.

### Maria

Maria é a personagem que patrulha a casa e representa a principal ameaça
durante a exploração.

Sua inteligência artificial possui diferentes comportamentos:

-   **Patrulha:** percorre pontos definidos no cenário.
-   **Investigação:** vai até uma posição onde percebeu atividade de
    Scooby.
-   **Perseguição:** tenta alcançar Scooby quando consegue
    identificá-lo.
-   **Procura:** verifica a região em que perdeu Scooby antes de retomar
    a patrulha.

Maria pode perceber Scooby pela visão e por ruídos associados à
movimentação. Por isso, correr em momentos inadequados pode aumentar o
risco de ser encontrado.

------------------------------------------------------------------------

## Mecânicas de jogo

### 1. Exploração e movimentação

O cenário é construído para ser explorado em escala maior que a de
Scooby. Móveis, caixas, mesas, bancos, prateleiras, corredores e
passagens funcionam como obstáculos e oportunidades de percurso.

A câmera acompanha a perspectiva de Scooby, permitindo observar o
ambiente a partir de sua altura. A movimentação combina controle
direcional, rotação pelo mouse, corrida e salto.

### 2. Coleta dos cinco biscoitos

Os cinco biscoitos são objetivos obrigatórios da missão.

-   Cada biscoito possui sua própria área de coleta.
-   O HUD atualiza o contador conforme Scooby encontra os itens.
-   Ao atingir `5/5`, a bolinha é liberada.
-   Os biscoitos também podem recuperar parte da vida de Scooby,
    respeitando o limite máximo de corações.

A coleta dos biscoitos é importante tanto para avançar na missão quanto
para manter Scooby em melhores condições.

### 3. Resgate da bolinha

A bolinha só pode ser coletada depois que todos os cinco biscoitos forem
encontrados.

Quando Scooby chega perto o suficiente, o jogador deve pressionar `E`.
Depois da coleta, uma representação visual da bolinha acompanha a
câmera/personagem, indicando que ela está sendo carregada.

A partir desse momento, o objetivo muda: em vez de continuar procurando
itens, Scooby precisa retornar à casinha sem ser capturado.

### 4. Furtividade e agachamento

O jogador pode agachar de duas maneiras:

-   **Ctrl:** agacha enquanto a tecla estiver pressionada.
-   **C:** alterna entre agachado e em pé; pressione novamente para
    mudar de estado.

Agachar reduz a velocidade de Scooby e diminui os parâmetros de
percepção de Maria, tornando mais fácil atravessar áreas vigiadas sem
chamar atenção.

O jogo também impede que Scooby se levante quando não existe espaço
livre acima dele, evitando que o personagem atravesse mesas, prateleiras
ou outros obstáculos baixos.

### 5. Maria: visão, audição e perseguição

Maria não se limita a caminhar aleatoriamente. Ela utiliza uma área de
visão, verifica a linha de visão e reage à movimentação de Scooby.

-   Se avistar Scooby, pode iniciar a perseguição.
-   Se perceber ruídos, pode investigar a posição aproximada.
-   Se perder Scooby de vista, procura na última região conhecida.
-   Depois de procurar, pode voltar à patrulha.

A melhor estratégia é observar o comportamento de Maria e escolher
quando caminhar, correr, agachar ou esconder-se.

### 6. Morder e movimentar móveis

Alguns objetos do cenário podem ser movimentados por Scooby.

1.  Aproxime-se de um objeto compatível.
2.  Pressione `G` para mordê-lo/segurá-lo.
3.  Use `W`, `A`, `S` e `D` para deslocá-lo.
4.  Pressione `G` novamente para soltar o objeto.

A movimentação respeita colisões e áreas de piso permitidas. Nem todo
objeto do cenário pode ser movido: a interação depende de o objeto estar
configurado como movimentável.

### 7. Desafio da janela

Em trechos que utilizam o percurso da janela, a passagem depende do
posicionamento correto de dois móveis: um banco e um baú.

-   Aproxime-se do banco e do baú.
-   Use `G` para morder/segurar cada móvel.
-   Use `WASD` para levar cada um até sua posição indicada.
-   Solte os móveis com `G`.
-   Quando os dois estiverem posicionados corretamente, a passagem é
    liberada.
-   Use `Espaço` para saltar pelos degraus e atravessar a janela.

A janela não deve ser tratada como uma passagem que pode ser atravessada
a qualquer momento: nesse desafio, primeiro é necessário montar o
percurso com os dois objetos.

### 8. Escalada

Scooby pode subir em superfícies compatíveis, como caixas, bancos,
pilhas de objetos e peitoris de janela.

Quando estiver próximo de uma superfície escalável e houver espaço livre
para chegar ao topo, pressione `E`. A escalada é contextual: estar perto
de qualquer móvel não significa necessariamente que ele possa ser
escalado.

### 9. Pendurada em bordas

Em determinadas bordas, Scooby pode agarrar-se manualmente em vez de
subir automaticamente.

Enquanto estiver pendurado:

-   `A` / `D`: deslocam Scooby lateralmente pela borda;
-   `W`: tenta subir para a superfície;
-   `S`: solta Scooby;
-   `Espaço` + `A` ou `D`: tenta transferir Scooby para outra superfície
    compatível;
-   `Q`: aciona a tentativa de agarrar uma borda, inclusive durante a
    janela de comando de um salto.

A possibilidade de agarrar ou transferir depende da geometria e dos
pontos de borda configurados no cenário.

### 10. Baús e esconderijos

Os baús de esconderijo permitem que Scooby entre e permaneça protegido
enquanto está dentro deles.

Fluxo de utilização:

1.  Aproxime-se do baú.
2.  Pressione `F` para abrir a tampa.
3.  Quando a tampa estiver suficientemente aberta, pressione `Espaço`
    para entrar.
4.  Dentro do baú, use o mouse para olhar para os lados.
5.  Pressione `F` para abrir ou fechar a tampa.
6.  Para sair, abra a tampa completamente e pressione `Espaço`.

Ao entrar, Scooby interrompe temporariamente a movimentação normal.
Maria pode investigar o último local em que percebeu o personagem e
depois voltar à patrulha. Aguarde um momento seguro antes de sair.

### 11. Vida e dano por queda

Scooby possui um sistema de vida representado por corações.

-   A configuração padrão do sistema prevê até **10 corações**.
-   Quedas acima do limite configurado causam dano.
-   A coleta de biscoitos pode recuperar até **3 corações por item**,
    sem ultrapassar o máximo.
-   Se a vida chegar a zero, Scooby retorna ao ponto inicial e recupera
    a vida.

A altura da queda e a quantidade de dano são parâmetros configuráveis no
componente de vida.

### 12. Captura e reinício

Se Maria alcançar Scooby, a tentativa é interrompida. A bolinha retorna
ao estado inicial e os cinco biscoitos voltam aos seus pontos de coleta,
permitindo que o desafio seja tentado novamente.

Após uma vitória ou captura, a tecla `R` pode ser utilizada para
reiniciar a partida, conforme o estado da cena.

------------------------------------------------------------------------

## Controles

Os comandos abaixo reúnem os controles gerais e as ações contextuais do
jogo. Algumas teclas possuem funções diferentes dependendo de Scooby
estar andando, pendurado ou dentro de um baú.

  -----------------------------------------------------------------------
  Tecla                               Ação
  ----------------------------------- -----------------------------------
  `W` `A` `S` `D`                     Movimentar Scooby

  `Mouse`                             Olhar ao redor

  `Shift`                             Correr

  `Espaço`                            Pular

  `Ctrl`                              Agachar enquanto segura

  `C`                                 Alternar entre agachado e em pé

  `G`                                 Morder/segurar móveis e interagir
                                      com objetos compatíveis

  `E`                                 Coletar a bolinha ou escalar
                                      superfícies compatíveis

  `Q`                                 Tentar agarrar uma borda

  `A` / `D` (pendurado)               Mover-se lateralmente pela borda

  `W` (pendurado)                     Subir para a superfície

  `S` (pendurado)                     Soltar-se da borda

  `Espaço` + `A` / `D` (pendurado)    Tentar transferir para outra borda

  `F`                                 Abrir/fechar a tampa do baú

  `Mouse` (dentro do baú)             Olhar para os lados

  `Espaço` (dentro do baú)            Sair do baú, depois de abrir a
                                      tampa

  `Esc`                               Abrir opções/pausar e liberar o
                                      cursor

  `R`                                 Reiniciar a tentativa após captura
                                      ou vitória
  -----------------------------------------------------------------------

**Interações contextuais:** a tecla `G` também é apresentada na tela de
controles para ações de interação com objetos e itens, como comer ou
beber quando esses elementos estiverem disponíveis no cenário. O
comportamento depende do objeto e da configuração da cena.

## Fluxo de uma partida

O ciclo principal de jogo pode ser resumido assim:

``` text
Iniciar a aventura
       |
       v
Explorar a casa
       |
       v
Encontrar 5 biscoitos
       |
       v
Liberar e pegar a bolinha
       |
       v
Evitar Maria e atravessar o percurso
       |
       v
Retornar à casinha do Scooby
       |
       v
Entregar a bolinha e vencer
```

O jogador precisa equilibrar exploração, movimentação e furtividade. A
pressa pode facilitar a travessia de um trecho, mas também pode fazer
Maria perceber Scooby.

## Interface e áudio

A interface foi projetada para manter os objetivos e as informações
importantes visíveis durante a partida.

Elementos presentes no HUD e nos menus incluem:

-   **Vida:** corações que indicam a condição de Scooby.
-   **Progresso:** contador dos biscoitos encontrados.
-   **Objetivo atual:** orientação sobre a próxima etapa da missão.
-   **Estado de Maria:** indicação do comportamento da personagem, como
    patrulha.
-   **Dicas de interação:** prompts contextuais que mostram a tecla e a
    ação disponível.
-   **Menu principal:** opções para jogar, consultar como jogar,
    visualizar a história, ajustar opções e sair.
-   **Opções:** volume geral, música, efeitos sonoros e tela cheia.

O projeto também contém efeitos sonoros para eventos de gameplay, como
coleta de biscoitos, coleta da bolinha, interação com baús, captura por
Maria e vitória na casinha.

------------------------------------------------------------------------

## Tecnologias utilizadas

  Tecnologia                                   Uso
  -------------------------------------------- --------------------------------------------------------
  **Unity 6.6.6f1**                            Engine e ambiente de desenvolvimento do projeto
  **C#**                                       Scripts de gameplay, interface e ferramentas de editor
  **Universal Render Pipeline (URP) 17.6.0**   Renderização gráfica
  **Unity Input System 1.20.0**                Leitura de teclado e mouse
  **AI Navigation 2.0.16**                     Navegação da Maria por NavMesh
  **Unity UI (uGUI) 2.6.0**                    Menus e elementos de interface

## Como abrir o projeto

1.  Baixe o repositório ou clone-o:

    ``` bash
    git clone https://github.com/DanielBaptista01/SausageRun3D.git
    ```

2.  Abra o **Unity Hub**.

3.  Selecione **Add / Adicionar projeto** e escolha a pasta
    `SausageRun3D` que contém `Assets`, `Packages` e `ProjectSettings`.

4.  Abra o projeto utilizando **Unity 6.6.6f1**.

5.  Aguarde a importação dos assets e a resolução dos pacotes.

6.  A cena do menu principal está em:

    `Assets/_SausageRun3D/MenuV24/Scenes/SR_MenuPrincipal_V24.unity`

7.  Abra essa cena e pressione **Play** para testar o menu dentro do
    Editor.

Para testar diretamente uma fase, abra a cena de gameplay desejada e
pressione **Play**. As cenas disponíveis e habilitadas para build podem
ser conferidas em `File > Build Profiles > Scene List`.

## Configuração importante do menu

No estado do repositório consultado, o campo `gameplayScenePath` do
`SRMenuV24Controller` está apontando para uma cena de backup:

`Assets/_SausageRun3D/AudioV23/SceneBackups/corrigir_som_ANTES_V238_20261128_234153_841.unity`

Essa cena está desabilitada na lista de cenas do
`ProjectSettings/EditorBuildSettings.asset`. Por isso, o botão **JOGAR**
pode exibir a mensagem de que a cena do jogo não foi encontrada.

Antes de testar o fluxo completo pelo menu:

1.  Abra a cena `SR_MenuPrincipal_V24`.
2.  Selecione o objeto que contém o componente `SRMenuV24Controller`.
3.  No Inspector, localize `Gameplay Scene Path`.
4.  Informe o caminho da cena de gameplay que será usada como principal
    --- por exemplo, `Assets/corrigir_cena.unity` ou
    `Assets/corrigir_checkpoint.unity`, conforme a versão que a equipe
    definir como atual.
5.  Confirme que a mesma cena está habilitada em
    `Build Profiles > Scene List`.
6.  Salve a cena.

As duas cenas citadas aparecem habilitadas no
`EditorBuildSettings.asset` consultado. A equipe deve definir qual delas
representa a versão principal antes de distribuir uma build.

## Estrutura do projeto

A organização principal do repositório é:

``` text
SausageRun3D/
├── Assets/
│   ├── _SausageRun3D/
│   │   ├── MenuV24/                 # Menu principal e seus recursos
│   │   ├── Models/                  # Modelos e animações
│   │   ├── AudioV23/                # Áudios e efeitos sonoros
│   │   └── Scripts/
│   │       ├── Player/              # Controle e habilidades de Scooby
│   │       ├── Enemy/               # IA da Maria
│   │       ├── Game/                # Objetivos, coleta e progressão
│   │       └── Gameplay/            # Interações e esconderijos
│   ├── Editor/                      # Ferramentas de configuração no Editor
│   ├── corrigir_cena.unity          # Cena de gameplay
│   └── corrigir_checkpoint.unity    # Cena de gameplay/checkpoint
├── Packages/                        # Dependências do Unity
└── ProjectSettings/                 # Configurações e cenas de build
```

### Scripts centrais

-   `ScoobyController.cs` --- movimentação, corrida, salto e controle da
    câmera.
-   `ScoobyAgachar.cs` --- agachamento e alteração da percepção de
    Maria.
-   `ScoobyMordida.cs` --- interação de mordida e movimentação de
    objetos.
-   `ScoobyEscalada.cs` --- escalada de superfícies compatíveis.
-   `ScoobyPendurar.cs` --- agarrar, percorrer e subir por bordas.
-   `ScoobyVida.cs` --- corações, dano por queda e recuperação.
-   `MariaAI.cs` --- patrulha, percepção, investigação, perseguição e
    captura.
-   `DesafioBiscoitos.cs` --- contagem dos cinco biscoitos e liberação
    da bolinha.
-   `BolinhaColetavel.cs` --- coleta e transporte da bolinha.
-   `SausageRunGameManager.cs` --- progressão, vitória e reinício.
-   `BauTesouroEsconderijo.cs` --- entrada, permanência e saída dos baús
    de esconderijo.
-   `PercursoJanelaMordida.cs` --- preparação do percurso com banco e
    baú para atravessar a janela.

------------------------------------------------------------------------

## Estado e observações

-   O conteúdo e as mecânicas descritos neste README foram organizados a
    partir dos textos do menu, dos scripts e das configurações presentes
    no repositório.
-   Algumas interações são contextuais e dependem de os objetos e
    componentes correspondentes estarem configurados na cena ativa.
-   O projeto contém cenas de trabalho e versões de correção. Antes de
    gerar uma build para distribuição, confirme qual cena é a versão
    principal e revise a lista do Build Profile.
-   O repositório consultado não contém um arquivo `LICENSE`. Portanto,
    a publicação pública do código não deve ser interpretada como
    autorização automática para reutilizar ou redistribuir modelos,
    texturas, áudio ou outros assets.

## Repositório

[DanielBaptista01/SausageRun3D](https://github.com/DanielBaptista01/SausageRun3D)
