"""Os 17 modelos do dono e o que cada um precisa de especial. O nome é o que vai para o arquivo do jogo."""
PASTA = 'Meshy_AI_'
MODELOS = {
    'm01': dict(arq='cherry_blossom_tree_3d_20261002'), 'm02': dict(arq='Realistic_Cherry_Maple_Tree_Model_20261121', miudo=0.32), 'm03': dict(arq='Whispering_Sakura_20261128', miudo=0.42, fundo=1.6, chapa=.035, raio_pe=.25, segue=.3, voxel=.011, enterra=.032), 'm04': dict(arq='cherry_tree_20261205', miudo=0.34),
    'm05': dict(arq='けやき_20260417', miudo=.30), 'm06': dict(arq='Blushing_Cherry_Tree_20261113', refeito=True), 'm07': dict(arq='bonsai_maple_leafy_20260913', miudo=0.30), 'm08': dict(arq='Golden_Canopy_20261115', miudo=0.32), 'm09': dict(arq='Emerald_Canopy_20260707'),
    'm10': dict(arq='Autumn_Sentinel_20261110'), 'm11': dict(arq='Autumn_Divide_20261115'), 'm12': dict(arq='Verdant_Solitude_20261102'), 'm13': dict(arq='Realistic_Tree_Model_20261128'), 'm14': dict(arq='Verdant_Sentinel_20261128'),
    'm15': dict(arq='fellable_oak_tree_3d_20261117'), 'm16': dict(arq='cherry_blossom_tree_3d_20261221', fundo=1.3), 'm17': dict(arq='Blossom_Guardian_20261012'),
}
# Só a madeira, para as árvores secas: os mesmos troncos, com todos os galhos.
MODELOS['s16'] = dict(MODELOS['m16'], de='m16', seco=True); MODELOS['s09'] = dict(MODELOS['m09'], de='m09', seco=True)
MODELOS['m11']['folha'] = 'm08'                                               # as duas amarelas dividem as ramadas
FOLHAS = [m for m, d in MODELOS.items() if 'folha' not in d and not d.get('seco')]    # linha e coluna de cada uma na folha de ramadas
_miudas = ('m08', 'm11', 's16', 's09'); _grandes = [m for m in MODELOS if m not in _miudas]
CASCAS = {m: (i % 4 * 1024, i // 4 * 1024, 1024) for i, m in enumerate(_grandes)}       # canto e lado de cada casca (as miúdas dividem um lugar)
CASCAS.update({m: (len(_grandes) % 4 * 1024 + i % 2 * 512, len(_grandes) // 4 * 1024 + i // 2 * 512, 512) for i, m in enumerate(_miudas)})
MEIO = 1.16                                                                  # ramadas de meia distância: um pouco maiores, para o miolo não aparecer entre elas
