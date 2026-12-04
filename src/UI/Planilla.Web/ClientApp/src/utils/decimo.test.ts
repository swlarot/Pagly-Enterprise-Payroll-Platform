import { describe, it, expect } from 'vitest';
import { cuatrimestreDe, listaAjustesPersona, faltaMotivo } from './decimo';

describe('cuatrimestreDe', () => {
  it('la primera partida cierra el 15 de abril y empieza el 16 de diciembre anterior', () => {
    expect(cuatrimestreDe(2026, 4)).toEqual({ desde: '2025-12-16', hasta: '2026-04-15' });
  });
  it('la segunda va del 16 de abril al 15 de agosto', () => {
    expect(cuatrimestreDe(2026, 8)).toEqual({ desde: '2026-04-16', hasta: '2026-08-15' });
  });
  it('la tercera va del 16 de agosto al 15 de diciembre', () => {
    expect(cuatrimestreDe(2026, 12)).toEqual({ desde: '2026-08-16', hasta: '2026-12-15' });
  });
});

describe('ajustes por persona del décimo', () => {
  it('solo manda los distintos de cero, con el motivo recortado', () => {
    expect(listaAjustesPersona({ '7': { monto: '16.67', motivo: ' Licencia ' }, '8': { monto: 0, motivo: '' } }))
      .toEqual([{ empleadoId: 7, monto: 16.67, motivo: 'Licencia' }]);
  });
  it('avisa cuando un ajuste no tiene motivo', () => {
    expect(faltaMotivo({ '7': { monto: -5, motivo: '  ' } })).toBe(true);
    expect(faltaMotivo({ '7': { monto: 0, motivo: '' } })).toBe(false);
  });
});
