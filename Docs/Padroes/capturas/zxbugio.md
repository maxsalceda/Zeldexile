# `-zxbugio`: Bugio Ruivo

Para o Bugio Ruivo (o macaco que luta com bastão: modelo, clipes, formas, combate, matas), rode com `-zxbugio`: o jogo salva `<nome>-retrato-1..4`,
`<nome>-ronco`, `<nome>-tiers`, `<nome>-<Clipe>-1..6` (os 23), `<nome>-forma-<Forma>-01..12` (cada golpe no herói parado), `<nome>-luta-001..250` (encontro real de
50 s: ronca, rebate pinha, salta com a vara, golpeia, recua no mortal, cai, vira pó), `<nome>-bando-01..90` (três, com a câmera do jogo), `<nome>-lugar-<bando>-dia|tarde|alto`,
`<nome>-noite` e `-dormindo`; sai com código 1 se um bando estiver fora da mata, se uma forma não acertar o herói parado ou a vara bater longe do chão, se a luta tiver menos de
quatro formas, repetir uma em seguida ou faltar salto, mortal, pinha ou pó, ou se dois do bando golpearem ao mesmo tempo. `-zxparte modelo,clipes,formas,luta,bando,lugares,noite`
roda só essas partes. Quem mudar tempo ou avanço de um clipe em `Tools/Bugio/bug_anima.py` muda também `Domain/BugioStaff.cs`.
