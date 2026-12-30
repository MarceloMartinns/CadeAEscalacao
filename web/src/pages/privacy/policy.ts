export interface PolicyTopic { title: string; paragraphs?: string[]; items?: string[] }

/**
 * Texto da política de privacidade. Precisa descrever o que o sistema faz de verdade: passou a guardar ou a mostrar um dado novo?
 * Mude aqui e também a data em `PrivacyEndpoints.PolicyVersion`, na API.
 */
export const policy: PolicyTopic[] = [
  {
    title: 'Quais dados guardamos',
    items: [
      'Conta: seu e-mail e sua senha. A senha é guardada embaralhada, e ninguém consegue lê-la.',
      'Cadastro: nome, sobrenome, apelido, data de nascimento, peso, altura, pé e mão preferidos, esportes e posições. A foto é opcional.',
      'Uso: clubes, jogos, placares, gols, assistências, cartões, votos, notas de habilidade, palpites, recordes e o que você escreve na Resenha.',
      'Pagamentos: valores e anotações que a diretoria do clube registra. O sistema não recebe dinheiro nem guarda dados de cartão.',
      'Avisos: se você ativar, o endereço que o navegador cria para enviar avisos ao seu aparelho.',
      'Denúncias: se você denunciar uma foto, guardamos o motivo, a data e quem denunciou.',
      'Aceite: o dia em que você aceitou esta política e a versão dela.',
    ],
  },
  {
    title: 'Para que usamos',
    items: [
      'Para o sistema funcionar: montar listas e times, calcular classificações e controlar os pagamentos do clube.',
      'Para proteger a sua conta e permitir a troca de senha por e-mail.',
      'Para mandar os avisos que você ativou. Você pode desligá-los quando quiser.',
    ],
    paragraphs: ['Não vendemos seus dados, não mostramos propaganda e não usamos ferramentas que seguem você em outros sites.'],
  },
  {
    title: 'Quem pode ver',
    items: [
      'Pessoas dos seus clubes veem sua ficha: nome, foto, idade, peso, altura, pé, mão, posições e resultados.',
      'Seu e-mail e sua data de nascimento não aparecem para os outros. Quem já sabe o seu e-mail completo pode encontrar você para um convite.',
      'Quem tem conta no sistema pode achar você pelo nome ou apelido e ver sua foto, por exemplo para convidar. Nos campeonatos públicos, todos com conta veem os participantes.',
      'A diretoria do clube vê a sua conta de pagamentos e dá uma nota interna aos jogadores.',
      'Seus votos são secretos: aparecem só as médias e os totais.',
      'Fotos denunciadas são analisadas pela diretoria do clube ou pelo administrador do sistema, que podem removê-las. As telas não mostram quem denunciou.',
      'As fotos ficam em endereços longos e difíceis de adivinhar, mas quem tiver o endereço consegue abrir a imagem sem entrar no sistema.',
    ],
  },
  {
    title: 'Empresas que ajudam o sistema a funcionar',
    paragraphs: ['Elas recebem só o necessário e podem guardar os dados em servidores fora do Brasil.'],
    items: [
      'Supabase: guarda o banco de dados e as imagens.',
      'Serviço de e-mail: envia o link para trocar a senha.',
      'Google, Apple ou Mozilla: entregam os avisos no aparelho, se você ativar.',
      'Google: confirma quem você é, se você escolher entrar com a conta dele.',
    ],
  },
  {
    title: 'Cookies',
    paragraphs: ['Usamos só os cookies necessários para você entrar e continuar conectado. O navegador também guarda se você dispensou o convite para ativar os avisos.'],
  },
  {
    title: 'Por quanto tempo guardamos',
    paragraphs: [
      'Guardamos seus dados enquanto você tiver conta. Você pode excluí-la quando quiser, em Meu cadastro.',
      'Ao excluir, apagamos seu e-mail, senha, cadastro, foto, avisos e textos da Resenha. Os resultados dos jogos e os valores do caixa do clube continuam, com o nome “Jogador removido”, para não mudar a classificação e as contas dos outros. As denúncias que você fez continuam sem o seu nome.',
    ],
  },
  {
    title: 'Seus direitos',
    paragraphs: ['A Lei Geral de Proteção de Dados (LGPD) garante a você o controle sobre os seus dados. Em Meu cadastro, você mesmo pode:'],
    items: [
      'Ver e corrigir seus dados.',
      'Baixar uma cópia deles, a qualquer hora.',
      'Desligar os avisos.',
      'Excluir a conta.',
    ],
  },
  {
    title: 'Se você joga sem ter conta',
    paragraphs: ['A diretoria do clube pode registrar só o seu apelido, para os jogos e os pagamentos. Para corrigir ou tirar esse registro, fale com ela.'],
  },
  {
    title: 'Mudanças nesta política',
    paragraphs: ['Se o texto mudar, a data no começo desta página muda junto.'],
  },
]
