# Corpus oficial C Larp Alpha 0.1

O corpus transforma decisões da linguagem em casos reproduzíveis.

- `accepted/`: programas que o compilador completo deve aceitar;
- `rejected/`: programas que deve rejeitar;
- `manifest.json`: oráculos, fase, recursos e resultados esperados.
- `diagnostics.json`: catálogo legível por máquina dos erros oficiais.
- `schema/`: contratos JSON Schema para revisão e ferramentas externas.

O comando:

```text
clarp corpus validate corpus
```

valida a integridade estrutural do corpus: JSON, IDs, paths, UTF-8, duplicações,
contagens e metadados.

O comando:

```text
clarp corpus lex corpus
```

executa o lexer real sobre todos os casos. Os cinco casos rejeitados na fase
léxica precisam produzir exatamente `L0001` a `L0005`; os outros 46 precisam
passar pelo lexer sem diagnósticos.

O comando:

```text
clarp corpus parse corpus
```

ignora os cinco casos que devem parar no lexer e executa o parser nos demais.
Sete casos precisam ser rejeitados com `P1001` a `P1006` ou `P1099`; 39 devem
produzir AST sem erros sintáticos.

O comando:

```text
clarp corpus semantic corpus
```

interrompe os 12 casos de front-end e analisa os outros 39. Os 22 aceitos
precisam ser semanticamente válidos; 17 precisam produzir exatamente o código
de resolução, tipo ou fluxo declarado no manifesto.

O comando:

```text
clarp corpus ir corpus
```

abaixa os 22 programas aceitos para IR tipada, executa o verificador interno e
confere que a formatação é determinística. Os 29 programas rejeitados param
antes dessa fase.

## Regras canônicas

- UTF-8 sem BOM;
- finais de linha LF;
- newline no fim do arquivo;
- paths relativos à raiz;
- todo `.clarp` precisa aparecer no manifesto;
- casos aceitos usam IDs `accept-NNN`;
- casos rejeitados usam IDs `reject-NNN`;
- casos rejeitados indicam um diagnóstico e um trecho `needle`.
- todo diagnóstico oficial precisa ter ao menos um caso de cobertura.
