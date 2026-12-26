# <img src="docs/images/icon.svg" width="40" alt=""> OpenSimJack

[English](README.md) · [Guia de uso](docs/UserGuide.pt-BR.md) · [Discord](https://discord.gg/2UTfEWSp27) · [Histórico](CHANGELOG.md)

Configure seus pedais SimJack pelo SimHub no Windows. O OpenSimJack é gratuito e de código aberto.

## [Baixar OpenSimJack 0.23.0 Beta 2 para Windows (.zip)](https://github.com/OpenSimJack/OpenSimJack/releases/download/v0.23.0-beta.2/OpenSimJack-0.23.0-beta.2.zip)

Na [página da versão](https://github.com/OpenSimJack/OpenSimJack/releases/tag/v0.23.0-beta.2), em **Assets**, escolha **OpenSimJack-0.23.0-beta.2.zip**. Os arquivos **Source code** são para desenvolvedores.

O ZIP contém apenas `OpenSimJack.Plugin.dll` e `OpenSimJack.SDK.dll` na raiz. As duas DLLs são necessárias. Os seis idiomas já estão incluídos.

O compartilhamento é opcional. Altere sua escolha em **Configurações → Privacidade**.

> **Beta** · Até agora, apenas o firmware **2.5.1** foi validado para gravação. Confira sua controladora antes de fazer alterações.

![Acelerador, freio e embreagem com curvas de resposta individuais](docs/images/pedals-pt-BR.png)

*Beta 1 com leituras simuladas. Os valores exibidos são exemplos.*

## Recursos

- Acompanhe os pedais em tempo real e veja como as zonas mortas e curvas afetam a resposta.
- Calibre cada sensor, ajuste a suavização e defina a carga máxima estimada do freio em kg ou lb.
- Salve perfis no PC e grave os ajustes em um pedal ou em todos os pedais visíveis.

## Compatibilidade

Você precisa do Windows e do [SimHub](https://www.simhubdash.com/). A controladora testada veio de um conjunto SimJack Ultimate. O USB identifica a controladora, por isso o modelo dos pedais, sozinho, não confirma a compatibilidade.

| Verificação da controladora | Valor validado |
|---|---|
| Produto USB | Simjack Pedals |
| VID / PID | `314B` / `012A` |
| Revisão USB | `0200` |
| Firmware | `2.5.1` |
| Configuração | `0x0206` com CRC válido |

A gravação exige uma única controladora identificável e um número de série válido. Versões anteriores, posteriores ou não confirmadas do firmware bloqueiam a gravação. O plugin não atualiza o firmware.

## Instalação

1. Instale o SimHub separadamente. Feche por completo o simulador, o SimJack Control e o SimHub.
2. Extraia `OpenSimJack-0.23.0-beta.2.zip`. Se encontrar a DLL antiga `User.SimJack.dll`, mova-a para fora da pasta do SimHub.
3. Copie **as duas DLLs** diretamente para a pasta de `SimHubWPF.exe`, normalmente `C:\Program Files (x86)\SimHub\`. Não é necessário criar subpastas nem copiar arquivos JSON.
4. Inicie o SimHub, habilite o OpenSimJack e abra o painel do plugin. Escolha se deseja compartilhar dados de uso e aguarde a primeira leitura. Pressione e solte cada pedal separadamente para conferir a resposta.

## Atualização, retorno e desinstalação

Ao abrir o painel, a verificação automática consulta o GitHub no máximo uma vez a cada 24 horas. Em **Configurações → Atualizações → Verificar agora**, faça uma consulta manual. Nessa seção também é possível desativar a consulta automática. **Baixar atualização** abre o download no navegador. A instalação é manual.

- **Atualizar** — Salve o perfil, feche o SimHub e guarde uma cópia das duas DLLs antigas fora da pasta dele. Extraia o novo ZIP e substitua as duas DLLs juntas.
- **Voltar à versão anterior** — Com o SimHub fechado, restaure as duas DLLs anteriores. Os ajustes gravados nos pedais permanecem inalterados.
- **Desinstalar** — Feche o SimHub e remova as duas DLLs do OpenSimJack. Perfis e backups permanecem em `%LOCALAPPDATA%\OpenSimJack`.

## Primeiros passos

| Ação | Resultado |
|---|---|
| Salvar perfil | Salva os ajustes apenas no PC. |
| Salvar no pedal | Grava um pedal e preserva edições pendentes nos demais. |
| Aplicar aos pedais | Grava os ajustes atuais dos pedais visíveis. O perfil no PC permanece intacto. |
| Atualizar | Lê novamente os ajustes da controladora. |

Salve o perfil antes de desconectar. Mantenha o SimHub aberto e o USB conectado até o fim da verificação. Se a gravação ficar sem confirmação, releia a controladora antes de decidir como prosseguir. Consulte o [guia de uso](docs/UserGuide.pt-BR.md).

## Modo demonstração

Sem controladora conectada ou com firmware não suportado, selecione **Modo demonstração** para explorar ajustes temporários. Nesse modo, a comunicação USB, a calibração e a gravação ficam desativadas. A desconexão nunca inicia a demonstração automaticamente.

## Idiomas

Português do Brasil, inglês, espanhol, francês, alemão e italiano. Escolha um idioma ou a detecção automática nas configurações.

## Suporte

Entre no [Discord do OpenSimJack](https://discord.gg/2UTfEWSp27). Use `#help` para dúvidas, `#bug-reporting` para falhas, `#feature-requests` para sugestões e `#releases` para anúncios. Remova dados pessoais dos registros antes de compartilhar.

## Licença e identidade

Copyright (c) 2026 Deivd Arantes

[GPL-3.0-only](LICENSE) · [Exceção para o SimHub](SIMHUB-EXCEPTION.md) · [Avisos de terceiros](THIRD-PARTY-NOTICES.md) · [Política de marca](TRADEMARKS.md)

O OpenSimJack é um projeto independente, sem vínculo, patrocínio ou endosso da SimJack ou do SimHub. Distribuído sem garantia na medida permitida por lei.
