# `-zxcrouch`: andar agachado, golpes agachado ou em pé, armas de duas mãos

Para o andar agachado, rode com `-zxcrouch -zxtri`: o jogo salva `<nome>-000..247` (agacha, anda, para e levanta), cada um de três lados.
Com `-zxgolpes espada|galho|duas|grande|tronco|machado|jura|lanca|maos`, `<nome>-000..319`: saca, golpeia, dá o pesado e guarda sem levantar (com `-zxempe`, em pé).
Procure mão, antebraço ou lâmina dentro da coxa; a lâmina entra e sai pela boca da bainha.
Arma de duas mãos (`WeaponDefinition.OnBack`) fica nas costas, nunca na cintura. `-zxarma <nome de drop>` (`jura_guaraci`, `montante`, `lanca`, `machado_lenhador`) põe essa arma no herói em qualquer captura: use com `-zxwalk`, `-zxcrouch -zxtri` e `-zxheroi anahi -zxcabelo -zxcostas`. Medida: `CrouchFlowTests.*OnTheBack`.
