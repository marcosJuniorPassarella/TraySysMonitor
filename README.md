# TraySysMonitor

[![Build](https://github.com/marcosJuniorPassarella/TraySysMonitor/actions/workflows/build.yml/badge.svg)](https://github.com/marcosJuniorPassarella/TraySysMonitor/actions/workflows/build.yml)

Monitor leve de **temperatura da CPU** e **uso de CPU** em tempo real, direto na área de notificação da barra de tarefas do Windows.

**Site:** https://marcosjuniorpassarella.github.io/TraySysMonitor/ · [English version](README.en.md)

![Prévia dos ícones](docs/icon-preview.png)

## Recursos

- **Um único ícone** na bandeja (16x16 em 100% de escala, proporcional em DPI maior): temperatura em dígitos + barra de uso de CPU.
- **Tooltip** com os valores exatos ao passar o mouse (`CPU 12% | Temp 49°C`).
- **Menu de contexto** (botão direito): alternar qual valor fica em destaque, ligar/desligar a inicialização com o Windows e sair.
- **Sem administrador, sem driver, sem serviço e sem rede.**
- Consumo medido: **~0% de CPU** e **~7 MB de RAM residente** após o trim automático.
- Cores adaptadas ao tema claro/escuro da barra e ao modo de alto contraste.
- Se o sensor parar de responder por 30 s, exibe `--` em vez de um valor antigo.
- Corrige sozinho o caminho da inicialização automática se o executável for movido.

## Requisitos

| Item | Necessário? |
|---|---|
| Windows 10 ou 11 (64 bits recomendado) | Sim |
| PowerShell 5.1 (já vem no Windows) | Sim |
| .NET Framework 4.x (já vem no Windows) | Sim |
| SDK, compilador extra ou Visual Studio | **Não** — o `csc.exe` do Windows é usado |
| Permissão de administrador | **Não** |

## Instalação rápida (sem compilar)

1. Baixe o [TraySysMonitor.exe](https://github.com/marcosJuniorPassarella/TraySysMonitor/releases/latest/download/TraySysMonitor.exe).
2. Execute o arquivo (Windows 10/11; o .NET Framework 4.x já vem no sistema).
3. Se o ícone não aparecer, ative-o em **Configurações > Personalização > Barra de tarefas > Ícones da bandeja do sistema** (Windows 11) ou **... > Selecionar quais ícones aparecem na barra de tarefas** (Windows 10).
4. Para iniciar com o Windows: botão direito no ícone > **Iniciar com o Windows**.

> O executável não tem assinatura digital; o SmartScreen pode pedir **Mais informações > Executar assim mesmo**.
>
> Guarde o executável em uma pasta permanente (por exemplo, `%LOCALAPPDATA%\TraySysMonitor`; evite a pasta Downloads) antes de ativar a inicialização com o Windows. Para desinstalar a versão rápida: desligue **Iniciar com o Windows** no menu, escolha **Sair** e apague o arquivo.

### Verificar o download (opcional)

Cada release publica também um arquivo `TraySysMonitor.exe.sha256`. Para conferir o executável baixado:

```powershell
(Get-FileHash .\TraySysMonitor.exe -Algorithm SHA256).Hash
```

Compare o resultado com o hash publicado na página da release.

## Instalação detalhada (compilando o código)

### 1. Obter o código

Com Git:

```powershell
git clone https://github.com/marcosJuniorPassarella/TraySysMonitor.git
cd TraySysMonitor
```

Sem Git: clique em **Code > Download ZIP**, extraia e abra o PowerShell na pasta extraída.

### 2. Abrir o PowerShell na pasta

No Explorer, segure **Shift** e clique com o botão direito em um espaço vazio da pasta: no Windows 11 escolha **"Abrir no Terminal"**; no Windows 10, **"Abrir janela do PowerShell aqui"**. Outra opção é digitar `powershell` na barra de endereço do Explorer. Ou:

```powershell
cd "C:\caminho\para\TraySysMonitor"
```

### 3. Liberar scripts (somente se o Windows bloquear)

Se aparecer erro de execução de script, rode no **mesmo terminal** (vale só para esta janela):

```powershell
Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass
```

### 4. Compilar

```powershell
.\build.ps1
```

Isso gera `bin\TraySysMonitor.exe`. Nada é instalado nesta etapa.

### 5. Instalar

```powershell
.\install.ps1
```

O instalador:

1. encerra uma instância antiga, se existir;
2. copia o executável para `%LOCALAPPDATA%\TraySysMonitor\`;
3. registra a inicialização automática em `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`;
4. inicia o app;
5. tenta promover o ícone para a área visível da bandeja.

### 6. Confirmar que o ícone aparece

O ícone deve surgir na área de notificação (perto do relógio).

- **Windows 11:** se ele estiver na bandeja oculta, abra **Configurações > Personalização > Barra de tarefas > Ícones da bandeja do sistema** e ative **TraySysMonitor**.
- **Windows 10:** **Configurações > Personalização > Barra de tarefas > Selecionar quais ícones aparecem na barra de tarefas**.
- Também é possível clicar na seta `^` da bandeja, arrastar o ícone para fora ou usar o menu de contexto dele.

### 7. Usar

- **Passar o mouse:** mostra `CPU xx% | Temp xx°C`.
- **Botão direito:** abre o menu:
  - **Mostrar CPU em destaque** — alterna entre temperatura em destaque (padrão) e CPU em destaque;
  - **Iniciar com o Windows** — liga/desliga a inicialização automática;
  - **Sair** — encerra o app.

### Atualizar

```powershell
git pull
.\build.ps1
.\install.ps1
```

O `install.ps1` encerra a instância antiga e inicia a nova.

Quem usa a instalação rápida ou baixou o ZIP deve baixar novamente a versão mais recente na página de Releases e substituir o executável.

### Desinstalar

```powershell
.\uninstall.ps1
```

Remove o processo, a inicialização automática, as configurações, o log e os arquivos em `%LOCALAPPDATA%\TraySysMonitor`.

Manualmente: desligue **Iniciar com o Windows** no menu, saia pelo **Sair** e apague a pasta `%LOCALAPPDATA%\TraySysMonitor`.

### Rodar sem instalar

```powershell
.\bin\TraySysMonitor.exe
```

Funciona, mas sem inicialização automática e sem promoção do ícone. Só uma instância roda por vez.

## Solução de problemas

| Sintoma | Causa provável | Solução |
|---|---|---|
| `... não é reconhecido como nome de cmdlet` ou erro de execução de script | Política de execução do PowerShell | `Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass` |
| "O Windows protegeu seu PC" (SmartScreen) | Executável sem assinatura digital | **Mais informações > Executar assim mesmo** |
| Antivírus alerta sobre o executável | Binário não assinado / heurística | Confira o código-fonte; adicione uma exceção se confiar |
| Ícone não aparece na barra | O Windows esconde ícones novos | Ative em **Configurações > Personalização > Barra de tarefas > Ícones da bandeja** (Windows 11) ou **... > Selecionar quais ícones aparecem na barra de tarefas** (Windows 10) |
| Temperatura mostra `--` | Sensor ACPI/WMI indisponível | Veja `%LOCALAPPDATA%\TraySysMonitor\error.log`; reinicie o app |
| Não abre uma segunda instância | Comportamento intencional | Use a instância já em execução |
| CPU em 100% mostra `99` | Dois dígitos não cabem em 16x16 | A barra mostra 100%; o tooltip mostra o valor real |

Log de erros: `%LOCALAPPDATA%\TraySysMonitor\error.log` (rotacionado em 256 KB).

## Segurança e privacidade

- **Sem rede:** o app não abre conexões.
- **Sem privilégios de administrador**, sem driver de kernel e sem serviço.
- Leitura somente consulta dos sensores que o Windows expõe:
  - temperatura: zona térmica ACPI via WMI (`Win32_PerfFormattedData_Counters_ThermalZoneInformation`);
  - CPU: `GetSystemTimes`.
- Configuração em `HKCU\Software\TraySysMonitor`; autostart em `HKCU\...\Run`; log local.
- Nada é enviado para fora da máquina. Código aberto e auditável.

## Consumo medido (Ryzen 5 5500U, Windows 11)

| Métrica | Valor |
|---|---|
| CPU | ~0% (0,000% das 12 threads lógicas) |
| RAM residente | ~7 MB após trim (pico ~33 MB antes) |
| RAM privada | ~23 MB |
| Vazamentos GDI/handles | nenhum observado |

O ícone só é redesenhado quando o valor exibido muda. O app faz um trim de working set aos 30 s e a cada 10 min, devolvendo páginas frias ao sistema.

## Como funciona

- Uma thread de fundo consulta a zona térmica a cada 10 s, reutilizando o mesmo objeto WMI.
- O uso de CPU vem de deltas de `GetSystemTimes` a cada 2 s (custo desprezível).
- O ícone é desenhado em memória com a fonte Tahoma Bold em tamanho proporcional (12 px em 16x16) e convertido para `HICON`, com descarte correto dos recursos GDI.
- A máxima temperatura entre as zonas ACPI é usada como temperatura da CPU.

## Estrutura do projeto

```
TraySysMonitor/
├─ TraySysMonitor.cs       # aplicativo completo
├─ AssemblyInfo.cs         # metadados do executável
├─ app.manifest            # DPI awareness + asInvoker
├─ build.ps1               # compila com o csc.exe do Windows
├─ install.ps1             # instala em %LOCALAPPDATA% + autostart
├─ uninstall.ps1           # remove tudo
├─ test.ps1                # teste de regressão do ícone
├─ docs/icon-preview.png   # prévia
└─ .github/workflows/      # CI de build
```

## Desenvolvimento

```powershell
# Compilar
.\build.ps1

# Compilar com o modo de prévia do ícone
.\build.ps1 -Preview

# Gerar PNGs de prévia em %TEMP%\TraySysMonitor-preview
.\bin\preview\TraySysMonitor.exe --dump-icons

# Testes (72 ícones, comparação pixel a pixel)
.\test.ps1
```

O `test.ps1` valida, entre outras coisas, que CPU 100% nunca desenha `-0`, que temperatura 100 °C é limitada a 99 e que o estado sem sensor difere de 0 °C.

Contribuições são bem-vindas: abra uma issue ou um pull request.

## Perguntas frequentes

**Como ver a temperatura da CPU na barra de tarefas do Windows 11?**
Instale o TraySysMonitor (instalação rápida ou compilando) e ele mostra a temperatura em dígitos e o uso de CPU como barra no ícone da bandeja. Se o ícone ficar oculto, ative-o em **Configurações > Personalização > Barra de tarefas > Ícones da bandeja do sistema**.

**O app precisa de administrador ou driver?**
Não. Ele lê a zona térmica ACPI que o Windows expõe via WMI, sem driver, serviço ou privilégios elevados.

**Quanto de RAM e CPU ele consome?**
Cerca de 7 MB residentes após o trim automático (23 MB privados) e ~0% de CPU.

**Funciona no Windows 10?**
Sim, em Windows 10 e 11.

**Como iniciar com o Windows?**
Botão direito no ícone > **Iniciar com o Windows**. O `install.ps1` também configura.

**De onde vem a temperatura?**
Da zona térmica ACPI mais quente exposta pelo Windows. É uma leitura do sistema, não o Tctl exato do processador, e pode variar conforme o firmware.

**Qual a diferença para HWiNFO, Core Temp ou Rainmeter?**
Essas ferramentas têm muito mais sensores, gráficos e personalização. O TraySysMonitor faz uma coisa só, com o mínimo de recursos: temperatura e CPU em um ícone, para ficar rodando o dia inteiro.

## Licença

[MIT](LICENSE). Este projeto não é afiliado à Microsoft.
