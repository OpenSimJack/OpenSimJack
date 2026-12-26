# OpenSimJack · Guia de uso

[Instalação](../README.pt-BR.md) · [English](UserGuide.md) · [Discord](https://discord.gg/2UTfEWSp27)

## Compartilhamento opcional de dados de uso

Ao abrir o painel pela primeira vez após instalar a Beta 2, você pode permitir ou recusar o envio sem perder recursos. Em **Configurações → Privacidade**, é possível mudar a escolha e consultar o último envio bem-sucedido.

Com sua autorização, o plugin envia um identificador aleatório da instalação e informa se já detectou uma controladora compatível e se já confirmou uma gravação individual ou conjunta. Ao desativar o compartilhamento, os envios param e os dados anteriores são mantidos.

O plugin envia os dados ao receber sua autorização, quando cada evento ocorre pela primeira vez e ao abrir o painel após pelo menos 24 horas da última tentativa. O envio não inclui nome, número de série, perfis ou ajustes dos pedais.

## Antes de alterar os ajustes

Feche o SimJack Control e o simulador. O monitoramento USB começa após sua escolha sobre o envio de dados de uso. Aguarde a leitura e confira a controladora e o firmware na engrenagem. Salve um perfil com os ajustes atuais. Para guardar uma cópia específica da controladora, ative o backup automático antes da gravação nas configurações. Ele começa desligado.

Se o firmware não puder ser confirmado, use **Atualizar**. Se a versão ainda não foi validada, explore a interface em **Modo demonstração** ou informe a versão no Discord. Os ajustes da demonstração são temporários. Saia da demonstração para retomar a detecção.

## Leitura do gráfico

Durante o uso normal, a porcentagem grande e a barra mostram o sinal USB real. **Entrada** é a leitura normalizada antes das zonas mortas. **Saída** mostra a prévia das zonas e da curva antes da suavização do firmware. Uma diferença entre a prévia e o sinal USB pode ser normal.

- Arraste uma linha vertical ou edite o percentual. O duplo clique na linha zera aquela zona morta.
- Escolha uma das cinco curvas. Dê duplo clique em um ponto para igualar a saída à entrada sem mover os demais pontos. O marcador amarelo acompanha a prévia e o branco indica o ponto editável.
- **Inverter prévia** afeta apenas a visualização local. Alterar uma curva não exige recalibração.

## Calibração e carga do freio

1. Selecione **Calibrar** em um pedal. Solte e pressione o pedal até os limites desejados em até 15 segundos. A captura usa os extremos observados, por isso evite picos acidentais.
2. **Finalizar** fica disponível após uma variação de 500 contagens do sensor. Confira os limites. No freio, mantenha a carga anterior ou use o pico medido. Repita ou cancele se necessário.
3. Confirme para atualizar a prévia local. Confira a resposta antes de escolher **Salvar no pedal**. Se o cabo for desconectado durante a captura, ela será cancelada e a calibração anterior será preservada.

Ajuste o controle do freio ou digite a carga e pressione Enter. A estimativa usa 270 contagens por kg acima do mínimo calibrado. O alvo considera a zona superior. A faixa precisa caber em uma leitura de 16 bits com sinal. Um valor exibido na escala não indica a capacidade mecânica do pedal.

## Perfis e backups

**Novo** cria um perfil com os ajustes da tela. **Salvar perfil** atualiza a cópia local. Carregue um perfil para revisá-lo antes de aplicar. Use **Mais** para renomear ou excluir. **Descartar** restaura na tela a última leitura USB. Os estados do perfil e dos pedais são independentes.

Perfis OpenSimJack preservam os limites físicos da controladora atual. A importação também aceita rascunhos antigos e SimJack Pedals v1. Confira o alvo do freio, que pode alterar seu limite superior. A exportação para SimJack Control v1 inclui a calibração atual. Confira o arquivo antes de compartilhar.

| Dados locais | Pasta |
|---|---|
| Perfis | `%LOCALAPPDATA%\OpenSimJack\Profiles` |
| Backups opcionais por dispositivo | `%LOCALAPPDATA%\OpenSimJack\Backups` |
| Logs | `%LOCALAPPDATA%\OpenSimJack\Logs` |

## Gravação e reconexão

**Salvar no pedal** grava a calibração, as zonas, a suavização e a curva de 11 pontos do canal selecionado. **Aplicar aos pedais** grava os pedais visíveis juntos. Uma embreagem oculta mantém seus ajustes gravados. Mantenha o cabo conectado até a releitura. O plugin nunca repete automaticamente uma gravação sem confirmação.

| Evento | Comportamento |
|---|---|
| Trocar de painel ou minimizar | A sessão USB e as edições pendentes são preservadas. |
| Reconexão normal | A configuração é recarregada. Edições não salvas podem ser perdidas. |
| Reconexão após gravação individual | As demais edições são preservadas se a identificação e os dados conferirem. |
| Reconexão após gravação conjunta | Todos os ajustes enviados são conferidos. |
| Gravação sem confirmação | Releia a mesma controladora e compare os dados com os ajustes locais antes de decidir se deve gravar novamente. |

## Diagnóstico

Para testar o curso, solte, pressione e solte cada pedal separadamente. O teste procura uma passagem de até 2% para pelo menos 98% e retorno, ou o inverso. Picos breves podem passar despercebidos. Reiniciar o teste apenas limpa as medições.

Em **Diagnóstico**, o nível padrão é WARNING. DEBUG acrescenta tempos USB e detalhes da calibração. OFF interrompe o registro. A exportação gera um ZIP de diagnóstico com relatório e registros disponíveis. A série é mascarada. Perfis e backups ficam de fora. Revise o arquivo antes de enviá-lo em `#bug-reporting`. Inclua versões do plugin, SimHub e firmware e os passos para reproduzir a falha.

## Idioma

A seleção automática tenta o idioma do SimHub, depois o do Windows e por fim o inglês. Para outro idioma, use o [modelo em inglês](../OpenSimJack.Plugin/Languages/en-US.json) e salve em UTF-8, por exemplo em `OpenSimJack\Languages\nl-NL.json` dentro da pasta do SimHub. Preserve as chaves e os parâmetros. Reinicie o SimHub. Textos ausentes usam inglês. Arquivos externos não substituem as seis traduções incluídas.
