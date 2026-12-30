# Battery Widget

Um widget leve para a área de trabalho do Windows que mostra a bateria dos seus periféricos sem fio, como teclados, fones, mouses e controles, num cartão pequeno e minimalista.

![Battery Widget](docs/preview-widget.jpg)

## O que ele faz

- **Encontra os aparelhos sozinho.** A cada 60 segundos ele procura periféricos sem fio conectados e cria uma linha para cada um. Quando um aparelho é desconectado, a linha some.
- **Identifica o tipo.** Cada linha tem um ícone de teclado, mouse, headset, fone intra-auricular, caixa de som, controle ou genérico. O nome vem do próprio aparelho.
- **Mostra o nível e a carga.** A barra é verde-água acima de 50%, âmbar entre 20% e 50% e vermelha abaixo de 20%. Um raio indica que o aparelho está carregando. Se o aparelho estiver dormindo ou desligado, a linha fica apagada e mostra a última leitura.
- **Gasta pouco.** Em média usa cerca de 0,02% de CPU e uns 80 MB de memória. Não precisa de serviço em segundo plano nem de .NET extra, porque usa o .NET Framework que já vem no Windows 10 e 11.

## Instalação

Requisitos: Windows 10 ou 11 de 64 bits.


1. Baixe o `BatteryWidget-Setup-<versão>.exe` em [Releases](../../releases/latest).
2. Execute o instalador. Ele não pede administrador e instala só para o seu usuário.
3. Se quiser, marque **Iniciar com o Windows** durante a instalação.

Se preferir não instalar, baixe o `BatteryWidget-portable-<versão>.zip`, extraia e abra o `BatteryWidget.exe`.

> O Windows SmartScreen pode avisar que o aplicativo é desconhecido, porque o executável não é assinado. Clique em **Mais informações → Executar assim mesmo**.

## Como usar

- **Onde fica:** o widget aparece no canto superior direito e fica *atrás* das janelas, como um widget de verdade. Use **Win + D** para ver a área de trabalho.
- **Mover:** arraste o cartão. A posição fica salva.
- **Detalhes:** passe o mouse sobre um aparelho para ver o modo de conexão e a hora da última leitura.
- **Atualizar na hora:** passe o mouse sobre o widget e clique na seta circular no canto superior direito.
- **Renomear ou ocultar:** clique com o botão direito em um aparelho.
- **Menu da bandeja:** o ícone de bateria perto do relógio tem as opções:
  - **Atualizar agora**
  - **Mostrar aparelhos ocultos**
  - **Iniciar com o Windows**, que liga ou desliga a inicialização automática
  - **Sair**

As configurações ficam em `%APPDATA%\BatteryWidget\settings.ini`.

## Aparelhos suportados

| Como o aparelho se conecta | O que o widget mostra |
|---|---|
| **Bluetooth**, quando o Windows recebe a bateria | Nível em % |
| **Dongle USB** que segue o padrão HID de bateria | Nível em % |
| **Controle de Xbox sem fio** | Nível aproximado (vazia, baixa, média, cheia) |
| **Aula F75 HE** pelo dongle 2.4G (`0C45:FEFE`) | Nível em %, modo e carga |
| **Corsair Virtuoso Wireless** pelo dongle (`1B1C:0A42`) | Nível em % e carga |
| **Delux M900 Pro** pelo receptor 2.4G (`1D57:FA65`) | Nível em % e carga |
| **Redragon H510 Zeus Pro** pelo dongle (`040B:0897`) | Só conectado ou carregando pelo cabo, porque o dongle não informa o nível |

Aparelhos com fio e sem bateria não aparecem.

![Ícones por tipo de aparelho (exemplo com aparelhos simulados)](docs/exemplo-todos-os-tipos.png)

### Por que meu aparelho não aparece com nível?

Muitos dongles 2.4G usam um protocolo próprio de cada marca para informar a bateria. Esses só funcionam quando alguém adiciona o protocolo do modelo. Por segurança, o widget **nunca envia comandos desconhecidos** para aparelhos: ele só usa consultas de leitura já documentadas.

Quer adicionar o seu aparelho? Abra uma [issue](../../issues) com o modelo e o VID:PID do dongle. Para descobrir o VID:PID, rode no PowerShell:

```powershell
Get-PnpDevice -PresentOnly | Where-Object InstanceId -match 'VID_' | Select-Object FriendlyName, InstanceId
```

## Compilar a partir do código

Não precisa instalar nada além do Windows:

```cmd
build.cmd
```

O executável é gerado em `bin\BatteryWidget.exe`. O build usa o compilador C# do .NET Framework 4 (`csc.exe`), que já vem no Windows. Para gerar o instalador, use o [Inno Setup 6](https://jrsoftware.org/isinfo.php) com `installer\BatteryWidget.iss`.

Cada tag `v*` enviada ao GitHub dispara o build automático, que publica o instalador e o zip em Releases.

## Créditos

Os protocolos de bateria foram baseados na documentação pública dos projetos [Wireless-Device-Battery-Monitor](https://github.com/krisgfx9/Wireless-Device-Battery-Monitor) e [HeadsetControl](https://github.com/Sapd/HeadsetControl) (Corsair) e foram confirmados com testes próprios. Nenhum código desses projetos foi copiado.

## Licença

[MIT](LICENSE)
