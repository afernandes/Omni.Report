# R3B · Texto no Designer

## Cópia de estilos

Ao copiar um rótulo com `new Style(BasedOn: "Body")`, o Designer gravava Arial 10 como fonte explícita. Uma mudança posterior da fonte de Body deixava de atingir a cópia. Agora a clonagem usa a mesma conversão de estilo da gravação e da leitura. A ausência de fonte continua representada por `null`, enquanto uma escolha explícita de Arial 10 continua gravada. Cada cópia mantém regras condicionais independentes.

## Responsabilidades

A pasta [Elements/Text](../src/Blazor/Reporting.Designer.Blazor/Features/Elements/Text) reúne o conteúdo, a tipografia e os mapeamentos de rótulo e caixa de texto.

- `ElementTextContent` mantém o texto literal, a expressão, os trechos imutáveis e os ajustes de altura. O rótulo usa o literal. A caixa de texto usa a expressão, os trechos, `CanGrow` e `CanShrink`. Código de barras e QR compartilham a expressão.
- `ElementTypography` converte a fonte e preserva alinhamento, quebra de linha e formato. O atributo `TextStyled` continua determinando a disponibilidade da formatação, inclusive para componentes externos.
- `ElementViewModel` mantém os acessos públicos e propaga as notificações. Os caminhos de expressão e o cálculo de altura do motor permanecem iguais. O Designer preserva trechos com estilos mistos sem oferecer edição individual de trechos.

## Validação local

Execute `dotnet test tests/Blazor/Reporting.Designer.Blazor.Tests -c Release`. Os testes em `ElementFontInheritanceTests` cobrem copiar, colar, desfazer, refazer e editar a cópia. Os casos em `ElementTextTests` verificam conteúdo, estilo, vínculo por expressão, dimensionamento e notificações. Os 714 testes do Designer passaram.

No Edge, no exemplo 01, a alternância de negrito e Ctrl+Z atualizaram o botão e o elemento no desenho. Na comparação com a referência da [R3A](refatoracao-r3a.md), as 353 assinaturas públicas declaradas em `ElementViewModel` coincidiram. Os dois componentes externos dos templates, reabertos em REPX e REPJSON, produziram PDFs com as mesmas dimensões, texto e pixels da referência.
