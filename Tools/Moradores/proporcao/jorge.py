"""Acerto final de silhueta do Jorge nos três níveis de detalhe, em milímetros."""
import numpy as np


def suave(a, b, x):
    t = np.clip((x-a)/(b-a), 0, 1)
    return t*t*(3-2*t)


def perfil(pontos):
    x = (pontos[:,0]+.000525)*1000
    h = (pontos[:,2]-1.759925)*1000
    lado = np.abs(x)
    delta = np.zeros_like(pontos)
    # A coroa tem dois volumes de tamanhos diferentes. O topo se inclina à
    # esquerda, as laterais voltam a encostar nas têmporas abaixo da franja.
    alturas = (39,46,56,64,72,82,94,105,117,128,138,149,159,166,173)
    esq = (0,3,-4,-2,1,-3,-1,1,4,-2,2,-3,6,2,0)
    dir_ = (0,-6,-4,-2,-1,-1,-3,1,-2,0,5,-4,-3,-8,0)
    faixa = suave(54,88,lado)*suave(.072,.019,pontos[:,1])*suave(39,46,h)
    delta[:,0] = faixa*np.where(x<0, np.interp(h,alturas,esq), np.interp(h,alturas,dir_))
    # A orelha começa ligeiramente abaixo da sobrancelha. Arredondar o
    # encontro com a têmpora sem alterar a distância dos olhos nem o nariz.
    orelha = suave(76,91,lado)*suave(-46,-15,h)*suave(23,11,h)
    delta[:,2] -= 2.1*orelha
    # A mecha central fica acima dos dois cachos que a ladeiam.
    delta[:,2] -= suave(146,166,h)*suave(20,46,lado)*(3.2+.7*(x>0))
    delta[:,0] += np.sign(x)*suave(61,83,lado)*np.interp(h,(-55,-20,0,10,22,36,44),(0,.25,-.3,-1.0,.1,.9,0))
    return delta*.001


def aplica(o, ro, lods, pasta, nome):
    for obj in [o, *lods]:
        me = obj.data
        coord = np.empty(len(me.vertices)*3, np.float32)
        me.vertices.foreach_get('co', coord)
        d = perfil(coord.reshape(-1,3)).ravel()
        assert np.max(np.abs(d)) < .009
        # Mesmo deslocamento para todas as expressões, preservando os deltas.
        blocos = [me.vertices]
        if me.shape_keys:
            blocos.extend(k.data for k in me.shape_keys.key_blocks)
        for pontos in blocos:
            pontos.foreach_get('co', coord)
            pontos.foreach_set('co', coord+d)
        me.update()
