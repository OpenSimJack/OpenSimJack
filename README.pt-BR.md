# OpenSimJack 0.22.2 alpha

Plugin independente para SimHub no Windows. Modelo alvo SimJack Ultimate 314B:012A, configuração 0x0206. Inclui código-fonte. Consulte [a licença](LICENSE) e [a permissão para o SimHub](SIMHUB-EXCEPTION.md).

## Conexão USB na 0.22.2

O plugin abre as interfaces USB somente ao exibir o painel pela primeira vez. Ao minimizar ou trocar de painel, mantém a sessão e as edições pendentes. A atualização visual de 25 Hz é suspensa. As leituras HID continuam e o estado da conexão é acompanhado a cada 200 ms. O retorno ao painel não dispara nova consulta de configuração. Use Atualizar para solicitar uma releitura. Uma desconexão real continua acionando a releitura ao reconectar, mesmo com o painel oculto. Ao encerrar o SimHub, a sessão termina.

## Estabilidade na 0.22.0

Com o SimHub fechado, copie as duas DLLs da pasta Plugin do pacote para a pasta do SimHub. Guarde a versão anterior de ambas para poder voltar. Não misture versões. O pacote não instala drivers nem atualiza firmware.

Ao trocar de painel, a gravação confirmada continua até a releitura. Mantenha o SimHub aberto e o cabo conectado. Se a gravação ficar sem confirmação, releia antes de decidir o que fazer. A reconexão comum continua carregando os dados da controladora e descarta edições locais não salvas.

DEBUG separa ausência de sinal, leitura, inicialização e recuperação total. A leitura já faz parte da inicialização. A fila prioriza ERROR, WARNING, INFO e DEBUG nessa ordem, inclusive após falha de escrita.

## Registro de eventos

Abra a engrenagem e expanda Diagnóstico. O padrão WARNING registra erros e alertas. ERROR registra apenas erros. INFO acrescenta eventos normais e DEBUG inclui tempos de operações e limites de calibração. OFF interrompe a coleta e mantém os arquivos anteriores. O nível escolhido fica salvo neste computador.

Os logs em inglês ficam em %LOCALAPPDATA%\OpenSimJack\Logs. A limpeza automática ocorre na inicialização com registro ativo e ao gravar. São mantidos até sete dias e 10 MB no total. Eventos repetidos são agrupados. Se o armazenamento falhar, o registro tenta novamente após 15 segundos. A fila comporta 512 eventos e prioriza erros. O relatório mostra a quantidade descartada na sessão.

Exportar diagnóstico cria um ZIP local com Diagnostics.txt e os registros disponíveis. A série USB aparece mascarada. Perfis e backups ficam fora do pacote. Confira o conteúdo antes de compartilhar. Limpar logs exige confirmação e mantém os ZIPs exportados. A sessão USB continua ativa depois da primeira abertura.

## Identificação da controladora

A engrenagem mostra produto, revisão, VID, PID, parte da série USB, firmware e estado de compatibilidade. O nome USB identifica a controladora. A montagem física não pode ser confirmada automaticamente.

A gravação exige a controladora testada no Ultimate (314B:012A, revisão USB 0200, produto Simjack Pedals), firmware 2.5.1, série válida e configuração 0x0206 verificada. O plugin confere novamente a identidade, a configuração e a versão antes de enviar os ajustes. O firmware mínimo é 2.5.1. Somente a versão 2.5.1 foi validada. Versões anteriores são incompatíveis e as posteriores aguardam testes e inclusão explícita na lista de versões validadas. Sem confirmação da versão, apenas o monitoramento passivo permanece disponível.

Controladoras com o mesmo VID e nome de produto, mas outro PID ou revisão, podem exibir telemetria passiva se as interfaces e os relatórios forem compatíveis. Nesse modo o plugin não consulta configurações nem envia ajustes. Pro e Mini ainda não foram validados.

## Idiomas na versão 0.22.2

Em Configurações → Geral, escolha Automático ou um idioma. A opção manual fica em language.settings junto às preferências do plugin. Em Automático, o plugin tenta o idioma do SimHub, depois o idioma de exibição do Windows e por último o inglês. Uma variante regional pode usar a tradução do mesmo idioma. A troca aguarda a conclusão da calibração e das operações USB.

As duas DLLs incluem português do Brasil, inglês, espanhol, alemão, francês e italiano. A seleção de kg ou lb é independente do idioma. A carga aceita ponto ou vírgula decimal. O relatório copiado pelo diagnóstico usa inglês e oculta parte do número de série. Os diálogos nativos de arquivos seguem o Windows.

### Traduções adicionais

Use OpenSimJack.Plugin/Languages/en-US.json do código-fonte como referência. Salve o JSON UTF-8 ao lado da instalação do plugin, na subpasta OpenSimJack/Languages, com o nome da cultura, por exemplo nl-NL.json. Reabra o painel em uma nova instância ou reinicie o SimHub para reler os arquivos. Mantenha as chaves e os parâmetros de formatação. Textos ausentes usam inglês. Arquivos inválidos, com chaves desconhecidas, repetidas ou parâmetros incompatíveis são ignorados. Os arquivos externos não substituem os seis idiomas incluídos.

## Interface 0.22.2

Configurações com seções em grafite, informações USB organizadas por campo e diagnóstico recolhível. A descrição do ponto da curva está na dica de Entrada e Saída.

Inferior fica embaixo e Superior fica em cima. Os rótulos ficam opacos ao passar o mouse. A carga aparece acima do marcador ou abaixo dele junto ao topo. Ao editar a zona superior do freio, a carga máxima é preservada. O limite ADC é compensado ao salvar e a gravação é bloqueada se a faixa não couber no dispositivo.

A engrenagem reúne as preferências de exibição e gravação. A unidade padrão é kg. A opção lb converte a exibição e a digitação sem alterar o formato dos perfis. O controle vertical ao lado da curva ajusta a carga máxima. A carga estimada em tempo real aparece ao lado da porcentagem do freio.

Escolha uma curva pelos cinco ícones. O ponto amarelo acompanha a prévia local e o branco identifica o ponto editável. Arraste as linhas verticais para a esquerda ou para a direita ou clique no percentual para editar uma zona morta. Duplo clique na linha zera a zona. Duplo clique no ponto restaura a saída linear. Entrada e Saída continuam vinculadas ao ponto selecionado.

O painel estreito mostra uma aba por pedal. Aplicar aos pedais inclui todos os canais habilitados, mesmo em outras abas. A embreagem desativada permanece intacta.

A confirmação e a recuperação automática USB começam ativadas. O backup começa desativado. A confirmação mostra somente alterações. Desativá-la dispensa a janela e mantém as verificações USB. A recuperação manual permanece disponível no diagnóstico quando o sinal falha. A cópia do diagnóstico mostra a série parcialmente ocultada.

## Tela de pedais

A entrada abaixo da barra mostra o sinal normalizado antes das zonas mortas. A saída prevista mostra o efeito imediato das zonas e da curva, antes do filtro do firmware. Na zona inferior a previsão é 0% e na superior é 100%. Inverter prévia troca esses extremos apenas na visualização. O percentual grande e a barra continuam mostrando a saída USB real.

A leitura começa automaticamente na primeira abertura do painel e quando o sinal retorna. Atualizar repete a consulta. O perfil correspondente é selecionado quando identificado. O rodapé separa o estado do arquivo no PC das alterações a aplicar aos pedais. O plugin verifica o firmware via USB antes de consultar os ajustes. Se a versão não puder ser confirmada, clique em Atualizar para repetir a leitura.

Na engrenagem, você pode ocultar a embreagem. Nesse modo, Aplicar aos pedais preserva a configuração da embreagem.

## Reconexão

Na primeira abertura do painel ou ao reconectar o cabo, a leitura USB válida substitui as edições locais e identifica o perfil correspondente. Ao trocar de controladora, as edições anteriores não são transferidas.

Quando a conexão retorna após Salvar no pedal, apenas o cartão gravado é atualizado. As outras edições são preservadas se a série e os dados USB conferirem. Uma falha de gravação mantém as edições e o aviso de erro. Em caso de divergência, a gravação fica bloqueada até uma nova leitura. Nenhuma gravação é repetida automaticamente.

## Indicadores no rodapé

O primeiro indicador compara a tela com o perfil selecionado no PC. Salvar perfil só fica disponível quando o perfil tem alterações. Sem perfil selecionado, use Novo para criar um.

O segundo indicador compara os ajustes graváveis dos cartões visíveis com os pedais. Verde indica que os valores coincidem. Laranja indica uma diferença ou restrição. Após aplicar os ajustes nos pedais, o perfil pode continuar modificado até você salvá-lo no PC.

## Perfis locais

Leia a configuração USB. Novo cria um perfil dos ajustes exibidos. Salvar perfil atualiza a cópia do PC. Carregar perfil abre os ajustes para revisão. Mais permite renomear ou excluir. Os arquivos ficam em %LOCALAPPDATA%\OpenSimJack\Profiles e não dependem do simulador ou carro.

Aplicar aos pedais exige confirmação e envia o conjunto dos cartões visíveis em uma única operação USB. A gravação individual continua disponível. A gravação conjunta usa os valores atuais da tela, incluindo calibrações confirmadas, e mantém o arquivo do perfil no PC intacto. Para alterar o arquivo use Salvar perfil. Os perfis OpenSimJack não copiam os limites físicos de outro equipamento. O alvo em kg pode modificar o limite superior do freio. A inversão permanece local.

Importar aceita perfis OpenSimJack, antigos rascunhos e SimJack Pedals versão 1. Os limites físicos externos são ignorados. Para o freio você pode aceitar a carga estimada do arquivo ou manter os limites do dispositivo atual. Exportar oferece o formato OpenSimJack e o do SimJack Control v1. A segunda opção inclui a calibração do equipamento atual com a carga escolhida. Revise antes de compartilhar ou usar em outro equipamento.

## Gravação individual de ajustes

Feche o simulador e o SimJack Control. Leia a configuração USB e edite o pedal desejado. Não é necessário recalibrar para alterar a curva. Após testar a prévia de 0 a 100%, clique em Salvar no pedal no cartão correspondente. Confira os valores e confirme. Mantenha o SimHub aberto e o USB conectado. O botão grava a calibração, as duas zonas mortas, a suavização, o tipo de curva e seus 11 pontos apenas no canal selecionado. A inversão é uma prévia local. Dê duplo clique em um ponto para alinhar sua saída à entrada (por exemplo, 70% para 70%). Os outros pontos permanecem intactos.

No freio, ajuste Carga máxima pelo controle ou clique no valor ao lado da barra, digite a carga na unidade exibida e pressione Enter. A estimativa considera 270 contagens por kg a partir do mínimo calibrado e compensa a zona superior selecionada quando você define um alvo em kg. A faixa precisa caber no ADC de 16 bits com sinal e ter pelo menos 500 contagens. O controle pode simular valores que não podem ser gravados. Para conferir, leia a configuração após a gravação e compare a saída USB e a carga estimada no fim do curso útil.

O plugin exige um único dispositivo compatível, serial HID, formato 0x0206 e CRC válido. Compara toda a configuração com a leitura anterior. Na engrenagem ao lado do status, o backup automático é opcional e começa desligado. A preferência fica salva para o usuário do Windows. Quando ativado, antes de gravar o plugin salva e verifica um backup em %LOCALAPPDATA%\OpenSimJack\Backups, separado por dispositivo. Após as duas confirmações USB, compara a releitura completa com os dados previstos. Se faltar telemetria e a instância USB for identificada, pode pedir permissão do Windows para uma tentativa de reinício dos pedais.

Se a verificação falhar, não repita a gravação. Reconecte os pedais se necessário e leia a configuração. Para mudar os limites, repita a calibração. As cópias anteriores permanecem no disco.

## Calibração local individual

Clique em Calibrar e mova o pedal durante até 15 segundos. A captura usa os extremos observados no sensor, inclusive se o pedal terminar pressionado. Finalizar antecipa a revisão. Não há exigência de curso relativo à calibração anterior. Evite picos acidentais e teste a resposta antes de confirmar. Durante a captura, a barra mostra a saída USB e o gráfico usa os ajustes anteriores. Na revisão, a barra e o gráfico mostram a prévia dos novos limites e a saída USB aparece separadamente. Finalizar só fica disponível a partir de 500 contagens de variação, a faixa mínima já exigida para gravação.

No freio, mantenha a carga anterior ou use o pico medido a partir do novo mínimo. A faixa para gravação precisa caber em 16 bits com sinal e ter ao menos 500 contagens ADC. Confirmar altera somente a tela. Repetir inicia outra captura. Cancelar descarta a captura. Para gravar, use Salvar no pedal ou Aplicar aos pedais.

A interface do plugin fica bloqueada durante operações USB. Limites por fase em segundos — leitura 5, preparação e gravação 10, reconexão 15, verificação 10. O tempo total pode somar várias fases. Uma operação do Windows ainda pendente pode atrasar nova tentativa. O plugin nunca repete uma gravação automaticamente. Após uma falha, releia o mesmo dispositivo. Se houver divergência, escolha Manter ajustes locais ou Carregar ajustes dos pedais. Uma reconexão normal recarrega os dados USB.

## Diagnóstico de curso

A leitura da embreagem no eixo X foi confirmada pelo usuário. Abra o diagnóstico de curso pela engrenagem após ler a configuração. Solte, pressione e solte cada pedal individualmente. No freio use a força habitual da sua calibração. Reiniciar teste zera apenas os dados do diagnóstico.

Curso completo indica uma sequência de saída USB de até 2%, pelo menos 98% e retorno até 2%, ou o inverso. Os limites são tolerâncias do teste. Observe também a faixa medida do sensor (ADC) e compare com a calibração lida. A amostragem da tela é de aproximadamente 25 Hz e pode perder picos breves. O teste não detecta presença física nem recalibra o dispositivo.

## Instalação

1. Feche o simulador, o SimHub e o SimJack Control. Guarde as DLLs antigas fora da pasta do SimHub, inclusive User.SimJack.dll se estiver presente.
2. Copie OpenSimJack.Plugin.dll e OpenSimJack.SDK.dll da pasta Plugin do pacote para a pasta do SimHub, ao lado de SimHubWPF.exe.
3. Abra o SimHub, habilite OpenSimJack e entre no painel Pedais. Aguarde a leitura automática.
4. Para voltar à versão anterior, feche o SimHub e restaure o par anterior de DLLs.

## Como testar

- Mova um pedal por vez. As barras mostram a saída USB real. Zero também pode indicar ausência do pedal.
- Compare os kg do freio com as leituras do SimJack Control em sessões separadas. A estimativa usa a diferença entre ADC bruto e mínimo calibrado dividida por 270. Pode passar da carga configurada. A escala do controle de 1 a 200 kg é para simulação e não comprova a capacidade mecânica do pedal.
- Ajuste Carga máxima, zonas, suavização, inversão e curva. Arraste os pontos ou selecione um ponto e digite a saída. A prévia usa os limites da leitura antes da suavização do firmware. A carga escolhida define o fim do curso útil antes da curva. A prévia não afeta o jogo. Os limites salvos no pedal alteram a saída USB.
- Descartar restaura os valores da última leitura USB na tela.
- Aguarde a leitura automática após a reconexão. A consulta USB solicita a configuração, sem gravar ajustes, reiniciar o USB ou alterar firmware.

## Compilação

Use MSBuild do Visual Studio com .NET Framework 4.8 Developer Pack e SimHub instalado.

    MSBuild OpenSimJack.sln /p:Configuration=Release
    OpenSimJack.Tests\bin\Release\OpenSimJack.Tests.exe

Se necessário, passe /p:SimHubDir="D:\SimHub". As DLLs recompiladas ficam em OpenSimJack.Plugin\bin\Release. Os testes usam dados sintéticos. 
