import type { TemplateIconName } from '@tessera-ts/templates'

/** Um assunto do tutorial. Nos textos, `**nome**` destaca o nome de um botão, aba ou tela. */
export interface GuideTopic {
  id: string
  title: string
  icon: TemplateIconName
  /** Para que serve, em uma ou duas frases. */
  intro: string
  /** O que fazer, na ordem. */
  steps?: string[]
  /** Regra ou detalhe que costuma gerar dúvida. */
  tip?: string
  /** Tela em que se faz isso, quando é a mesma para todo mundo. */
  link?: { href: string; label: string }
}

export interface GuideTab { value: string; label: string; title: string; description: string; icon: TemplateIconName; topics: GuideTopic[] }

const start: GuideTopic[] = [
  {
    id: 'cadastro', title: '1. Complete seu cadastro', icon: 'person',
    intro: 'Seus dados formam a sua ficha, que os colegas de clube veem.',
    steps: [
      'No menu, abra **Meu cadastro**.',
      'Confira nome, peso, altura, pé e mão. Se quiser, coloque uma foto e um apelido.',
      'Em **Modalidades que quer jogar**, marque os seus esportes.',
      'Em **Suas posições**, marque onde você joga em cada esporte.',
      'Clique em **Salvar cadastro**.',
    ],
    tip: 'Seu e-mail e sua data de nascimento ficam só com você. Os outros veem apenas a idade.',
    link: { href: '/perfil', label: 'Abrir Meu cadastro' },
  },
  {
    id: 'clube', title: '2. Entre no seu clube', icon: 'groups',
    intro: 'O clube é a sua turma: é nele que ficam os jogos, os membros e os pagamentos.',
    steps: [
      'No menu, abra **Clubes**.',
      'Em **Entrar em um clube**, escreva o nome dele e clique em **Procurar**.',
      'Clique em **Pedir para entrar** e espere a diretoria aprovar.',
      'Se o clube convidou você, o convite aparece no **Início**. Clique em **Aceitar**.',
    ],
    tip: 'Não encontrou? O clube pode ser privado. Peça para a diretoria convidar você.',
    link: { href: '/clubes', label: 'Abrir Clubes' },
  },
  {
    id: 'avisos', title: '3. Ative os avisos no celular', icon: 'bell',
    intro: 'O celular avisa quando a lista do jogo abre, quando chega um convite de clube e quando a votação começa.',
    steps: [
      'No celular, abra **Meu cadastro** e desça até **Avisos no celular**.',
      'Clique em **Ativar neste aparelho** e permita as notificações.',
      'Escolha quais avisos quer receber.',
    ],
    tip: 'No iPhone, primeiro instale o app: no Safari, toque em Compartilhar e em Adicionar à Tela de Início. Depois abra pelo ícone e ative os avisos.',
    link: { href: '/perfil', label: 'Abrir Meu cadastro' },
  },
  {
    id: 'inicio', title: '4. Acompanhe tudo pelo Início', icon: 'home',
    intro: 'O **Início** mostra o que precisa da sua resposta, os próximos jogos e a sua posição em cada campeonato. Na dúvida, comece por ele.',
    link: { href: '/', label: 'Abrir o Início' },
  },
]

const player: GuideTopic[] = [
  {
    id: 'lista', title: 'Confirmar se vou ao jogo', icon: 'calendar',
    intro: 'Cada jogo tem uma lista de quem vai. A diretoria abre a lista, e ela aparece no **Início**.',
    steps: [
      'No **Início**, clique no jogo.',
      'Se você é mensalista, seu nome já está na lista. Só mexa se não puder ir: clique em **Não vou, tirar meu nome**.',
      'Se você é suplente e quer jogar, clique em **Colocar meu nome**.',
      'Veja se ficou em **Vão jogar** ou em **Suplência**, que é a fila de espera.',
    ],
    tip: 'Quando alguém sai, a vaga passa sozinha para quem está na suplência. O mensalista que sai e depois volta disputa vaga, sem lugar garantido.',
  },
  {
    id: 'escalar', title: 'Montar os times quando sou o professor', icon: 'assignment',
    intro: 'O professor é quem escala os times daquele jogo. A cada jogo é a vez de um mensalista.',
    steps: [
      'Abra o jogo. Se faltar a dupla, escolha uma pessoa no campo **Dupla**.',
      'Clique em **Iniciar escalação**.',
      'Para cada jogador, escolha um dos dois times. As médias dos times aparecem na hora, para ajudar a equilibrar.',
      'Quando todos tiverem time, clique em **Enviar times para a dupla**.',
    ],
    tip: 'Você e a sua dupla não entram na divisão: ela escolhe um time e você vai para o outro. Por isso, capriche nos dois.',
  },
  {
    id: 'escolher', title: 'Escolher o time quando sou a dupla', icon: 'check',
    intro: 'Depois que o professor monta os times, a dupla decide em qual quer jogar.',
    steps: [
      'No **Início**, abra o jogo com o aviso “Escolha em qual time você joga”.',
      'Compare os times e as médias.',
      'Clique em **Escolher** no time que preferir. A escalação fica pronta.',
    ],
  },
  {
    id: 'votar', title: 'Votar no craque e no pereba', icon: 'star',
    intro: 'Depois do placar, quem jogou dá estrelas aos colegas e escolhe o melhor (craque) e o pior (pereba) da partida.',
    steps: [
      'Abra o campeonato e a aba **Jogos**.',
      'No jogo, clique em **Ver jogadores**.',
      'Dê as estrelas, escolha o craque e o pereba e clique em **Votar**.',
      'Confira e clique em **Confirmar voto**.',
    ],
    tip: 'O voto é secreto e não pode ser mudado. A votação fecha quando chega o dia do jogo seguinte, e o resultado só aparece para você depois de votar.',
  },
  {
    id: 'classificacao', title: 'Ver minha posição no campeonato', icon: 'trophy',
    intro: 'Cada jogador soma os próprios pontos. Abra o campeonato e use as abas:',
    steps: [
      '**Classificação**: a posição de cada um.',
      '**Histórico**: os pontos de cada jogador, jogo a jogo.',
      '**Estatísticas**: os artilheiros, as assistências e os cartões. Só aparece no futebol e no futsal.',
      '**Craques e perebas**: os mais votados da temporada.',
      '**Duplas e rodízio**: quem é dupla de quem e a fila de quem escala.',
    ],
    tip: 'O campo **Temporada** muda o período mostrado. Clique no nome de um jogador na Classificação para ver a ficha dele.',
  },
  {
    id: 'habilidades', title: 'Avaliar os colegas', icon: 'thumbUp',
    intro: 'As notas de 1 a 5 ajudam o professor a montar times parecidos.',
    steps: [
      'Abra o clube e a aba **Habilidades**.',
      'Ao lado do jogador, clique em **Avaliar**.',
      'Dê as notas e clique em **Salvar avaliação**.',
    ],
    tip: 'O voto é secreto: todos veem só a média. Este voto você pode mudar quando quiser.',
  },
  {
    id: 'amistosos', title: 'Jogar um amistoso', icon: 'play',
    intro: 'Amistoso é um jogo avulso do clube contra outro time. O convite aparece no **Início**.',
    steps: [
      'Clique em **Colocar meu nome** ou em **Não vou**.',
      'Para ver quem vai, abra o clube, a aba **Amistosos**, e clique em **Ver lista**.',
    ],
  },
  {
    id: 'meu-saldo', title: 'Ver quanto devo', icon: 'wallet',
    intro: 'Se o clube usa a cobrança, a conta é feita sozinha a partir dos jogos.',
    steps: [
      'Abra o clube e a aba **Pagamentos**.',
      'Em **Meu saldo**, veja se está em dia. Os jogos do mês e o Pix do clube também aparecem ali.',
      'Pague por fora, no seu banco, e avise a diretoria, que registra o pagamento.',
    ],
    tip: 'O sistema não recebe dinheiro: ele só anota. Cada membro vê apenas a própria conta.',
  },
  {
    id: 'diversao', title: 'Resenha, Bets e Recordes', icon: 'chat',
    intro: 'São as abas de diversão do clube. A diretoria pode desligar qualquer uma, então talvez você não veja todas.',
    steps: [
      '**Resenha**: converse com o clube e faça enquetes. Para começar, clique em **Novo tópico**.',
      '**Bets**: dê palpites com pontos de brincadeira. Não vale dinheiro.',
      '**Recordes**: as melhores marcas do clube.',
    ],
  },
]

const board: GuideTopic[] = [
  {
    id: 'criar-clube', title: 'Criar e ajustar o clube', icon: 'groups',
    intro: 'Quem cria o clube vira o presidente. Os vice-presidentes ajudam a dirigir.',
    steps: [
      'Abra **Clubes** e clique em **Criar clube**.',
      'Preencha o nome, as modalidades, as cores e o escudo. A chave Pix é opcional.',
      'Depois que os membros entrarem, escolha os vices em **Editar clube**.',
      'Na engrenagem no alto da tela do clube, ligue ou desligue as abas Resenha, Bets e Recordes.',
    ],
    tip: 'Só o presidente escolhe vices, passa a presidência, exclui jogos e exclui o clube.',
    link: { href: '/clubes', label: 'Abrir Clubes' },
  },
  {
    id: 'membros', title: 'Colocar as pessoas no clube', icon: 'add',
    intro: 'Tudo fica na aba **Membros** do clube.',
    steps: [
      'Para quem pediu para entrar, clique em **Aprovar**. Se a pessoa já joga no clube sem conta, escolha o registro dela para manter o histórico.',
      'Para chamar alguém, clique em **Adicionar jogador**, procure pelo apelido ou pelo e-mail completo e envie o convite.',
      'Para quem não usa o sistema, escolha **Jogador sem conta** e escreva o apelido.',
      'Clique em **Definir mensalistas** e marque quem joga sempre. Os outros ficam como suplentes.',
    ],
  },
  {
    id: 'fotos-denunciadas', title: 'Analisar uma foto denunciada', icon: 'warning',
    intro: 'Quando alguém denuncia a foto de um membro, a diretoria decide se ela continua.',
    steps: [
      'No **Início**, no aviso “Fotos denunciadas”, clique em **Analisar**.',
      'Veja a foto e os motivos.',
      'Clique em **Remover** para apagar a foto ou em **Manter** se não há problema.',
    ],
    tip: 'Ninguém vê quem denunciou. As fotos da própria diretoria e os escudos dos clubes são analisados pelo administrador do sistema.',
  },
  {
    id: 'criar-campeonato', title: 'Criar um campeonato do clube', icon: 'trophy',
    intro: 'Há dois tipos. No **individual**, os times mudam a cada jogo e os pontos são de cada jogador. No **por equipes**, as equipes são fixas.',
    steps: [
      'Abra o clube e a aba **Campeonatos**.',
      'Clique em **Criar individual** ou **Criar por equipes**.',
      'Preencha as regras: dia, horário, jogadores por time e pontos.',
      'No individual, abra a aba **Configuração** e clique em **Criar temporada** para dividir a classificação por período.',
      'Na aba **Duplas e rodízio**, clique em **Formar dupla** para juntar jogadores de nível parecido.',
    ],
    tip: 'Os critérios da classificação só podem mudar antes de a temporada começar.',
  },
  {
    id: 'jogo', title: 'Fazer um jogo, do começo ao fim', icon: 'calendar',
    intro: 'Este é o caminho de cada rodada do campeonato individual.',
    steps: [
      'No campeonato, aba **Jogos**, clique em **Abrir lista de jogo**. Marque quem já avisou que não vai e confira o professor sugerido.',
      'Clique em **Enviar no WhatsApp** para avisar o grupo.',
      'Se precisar, use **Colocar jogadores** ou **Goleiro de aluguel**.',
      'O professor monta os times e a dupla escolhe o dela. A diretoria também pode fazer isso por eles.',
      'Depois da partida, clique em **Lançar placar**. No futebol e no futsal, dá para marcar os gols, as assistências e os cartões de cada um.',
    ],
    tip: 'Errou? Use **Corrigir placar**: a classificação é refeita sozinha. Se alguém faltar depois da escalação pronta, use **Trocar jogador**.',
  },
  {
    id: 'cobranca', title: 'Cobrar os jogos', icon: 'wallet',
    intro: 'O sistema calcula quem deve e você só registra quem pagou. Fica na aba **Pagamentos** do clube.',
    steps: [
      'Clique em **Valores e regras** e informe o valor do mensalista, o do avulso e o prazo para sair da lista sem pagar.',
      'Se alguém já devia antes, informe em **Saldos iniciais**.',
      'Quando alguém pagar, clique em **Pagou** ou em **Registrar pagamento**.',
      'Para dividir uma despesa, como um churrasco, clique em **Novo rateio**.',
    ],
    tip: 'Quem jogou paga. O mensalista que sai da lista depois do prazo também paga. Você pode mudar isso em cada jogo.',
  },
  {
    id: 'abrir-amistoso', title: 'Marcar um amistoso', icon: 'play',
    intro: 'O adversário pode ser um clube do sistema ou outro time, só pelo nome.',
    steps: [
      'Abra o clube e a aba **Amistosos** e clique em **Abrir amistoso**.',
      'Escolha o adversário, a data, o local e o máximo de jogadores.',
      'Se o adversário for um clube do sistema, espere a diretoria dele aceitar.',
      'Depois do jogo, abra **Ver lista** e clique em **Lançar placar**.',
    ],
  },
]

const tournament: GuideTopic[] = [
  {
    id: 'participar', title: 'Participar de um campeonato', icon: 'search',
    intro: 'Os campeonatos do menu são abertos: não precisa ter clube para entrar.',
    steps: [
      'No menu, abra **Campeonatos** e procure em **Encontrar campeonatos**.',
      'Abra o campeonato e vá até a lista de participantes.',
      'Clique em **Pedir para entrar**, **Inscrever minha equipe** ou **Inscrever meu clube**. O botão depende do tipo do campeonato.',
      'Espere um organizador aceitar.',
    ],
    tip: 'Se você foi convidado, o convite aparece no **Início**.',
    link: { href: '/torneios', label: 'Abrir Campeonatos' },
  },
  {
    id: 'organizar', title: 'Organizar o meu campeonato', icon: 'trophy',
    intro: 'Qualquer pessoa pode criar um, de qualquer esporte ou jogo.',
    steps: [
      'Abra **Campeonatos** e clique em **Criar campeonato**.',
      'Escolha quem disputa (equipes, um contra um ou clubes) e o formato: pontos corridos, mata-mata ou grupos e mata-mata.',
      'Convide os participantes e responda aos pedidos.',
      'Com todos inscritos, clique em **Sortear e começar**. O sistema monta os jogos.',
      'Na aba **Jogos**, use **Marcar data** e **Lançar placar**. No futebol e no futsal por equipes, a aba **Estatísticas** soma os gols, as assistências e os cartões.',
    ],
    tip: 'Depois do sorteio as inscrições fecham, e não dá para desfazer.',
    link: { href: '/torneios', label: 'Abrir Campeonatos' },
  },
]

const words: GuideTopic[] = [
  { id: 'mensalista', title: 'Mensalista', icon: 'person', intro: 'Quem joga sempre. O nome já entra na lista de cada jogo, e a pessoa participa do rodízio de quem escala.' },
  { id: 'suplente', title: 'Suplente fixo e suplente esporádico', icon: 'person', intro: 'Quem joga quando sobra vaga. O fixo vem com frequência e o esporádico, de vez em quando. O campeonato pode dar preferência aos fixos.' },
  { id: 'professor', title: 'Professor', icon: 'assignment', intro: 'O mensalista que escala os times do jogo. É um rodízio: o primeiro da fila que vai ao jogo escala e depois passa para o fim. Quem falta mantém o lugar.' },
  { id: 'dupla', title: 'Dupla', icon: 'groups', intro: 'Duas pessoas de nível parecido. Quando uma escala, a outra escolhe em que time joga, e as duas ficam em times diferentes.' },
  { id: 'diretoria', title: 'Diretoria', icon: 'star', intro: 'O presidente e os vice-presidentes do clube.' },
  { id: 'temporada', title: 'Temporada', icon: 'calendar', intro: 'Um período do campeonato, como um semestre. A classificação soma os jogos desse período.' },
  { id: 'avulso', title: 'Avulso', icon: 'wallet', intro: 'Nos pagamentos, é o suplente que jogou e paga só por aquele jogo.' },
]

const questions: GuideTopic[] = [
  { id: 'sem-botao', title: 'Por que não vejo um botão que está no tutorial?', icon: 'info', intro: 'Alguns botões são só da diretoria, do professor ou da dupla. Outros aparecem só na hora certa: o de lançar placar, por exemplo, só surge com a escalação pronta.' },
  { id: 'sem-lista', title: 'Por que meu jogo não aparece no Início?', icon: 'info', intro: 'A lista só aparece depois que a diretoria abre. Se os colegas já veem o jogo, confira em **Clubes** se você é membro do clube.' },
  { id: 'fora-da-lista', title: 'A lista já fechou. Ainda posso entrar ou sair?', icon: 'info', intro: 'Sozinho, só dá para entrar com a lista aberta. Depois disso, fale com o professor do jogo ou com a diretoria.' },
  { id: 'posicao', title: 'Por que aparece “sem posição” no meu nome?', icon: 'info', intro: 'Falta marcar onde você joga. Abra **Meu cadastro**, marque as posições e salve.', link: { href: '/perfil', label: 'Abrir Meu cadastro' } },
  { id: 'sair', title: 'Como saio de um clube?', icon: 'info', intro: 'Abra o clube e a aba **Membros** e clique em **Sair do clube**. Os jogos que você disputou continuam na classificação. O presidente precisa passar a presidência antes.' },
  { id: 'denunciar', title: 'Vi uma foto imprópria. O que faço?', icon: 'info', intro: 'Abra a ficha do jogador e clique em **Denunciar foto**. Para o escudo do seu clube, abra as informações do clube, no alto da tela. Nas listas, o botão é o triângulo com exclamação.', tip: 'A denúncia é secreta. A foto continua aparecendo até alguém analisar.' },
  {
    id: 'meus-dados', title: 'Como baixo meus dados ou excluo minha conta?', icon: 'info',
    intro: 'Abra **Meu cadastro** e desça até **Meus dados**. Clique em **Baixar meus dados** ou em **Excluir minha conta**.',
    tip: 'A exclusão não tem volta. Os jogos antigos continuam na classificação com o nome “Jogador removido”.',
    link: { href: '/perfil', label: 'Abrir Meu cadastro' },
  },
]

/** O tutorial inteiro, separado por quem lê. Mudou o nome de um botão ou uma regra? Mude aqui também. */
export const guideTabs: GuideTab[] = [
  { value: 'comecar', label: 'Começar', title: 'Comece por aqui', description: 'Quatro passos para usar o sistema.', icon: 'rocket', topics: start },
  { value: 'jogador', label: 'Para jogadores', title: 'Para jogadores', description: 'O que você faz no dia a dia do clube.', icon: 'person', topics: player },
  { value: 'diretoria', label: 'Para a diretoria', title: 'Para a diretoria', description: 'Para o presidente e os vice-presidentes.', icon: 'groups', topics: board },
  { value: 'campeonatos', label: 'Campeonatos abertos', title: 'Campeonatos abertos', description: 'Os do menu Campeonatos, com ou sem clube.', icon: 'trophy', topics: tournament },
  { value: 'palavras', label: 'Palavras do sistema', title: 'Palavras do sistema', description: 'O que significa cada nome que aparece nas telas.', icon: 'info', topics: words },
  { value: 'duvidas', label: 'Dúvidas', title: 'Dúvidas comuns', description: 'Se a sua não estiver aqui, fale com a diretoria do clube.', icon: 'chat', topics: questions },
]
