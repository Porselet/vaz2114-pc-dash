-- === ДОБАВИТЬ В ФУНКЦИЮ sendPackage() В outgauge.lua ===
-- Расширенные биты под приборную панель ВАЗ-2114 (см. docs/02_protocol.md)

-- Бит 3 (0x0008): Габариты / Ближний свет (LOW_BEAM)
if electrics.values.lowbeam == 1 or electrics.values.parking == 1 then
  showLights = bit.bor(showLights, bit.lshift(1, 3))
end

-- Бит 4 (0x0010): Передние ПТФ (FOG_FRONT)
if electrics.values.fog == 1 then
  showLights = bit.bor(showLights, bit.lshift(1, 4))
end

-- Бит 10 (0x0400): Check Engine (CHECK_ENGINE)
if electrics.values.checkengine == 1 or electrics.values.checkengine == true then
  showLights = bit.bor(showLights, bit.lshift(1, 10))
end

-- Бит 11 (0x0800): Резерв топлива (LOW_FUEL)
if electrics.values.lowfuel == 1 or electrics.values.lowfuel == true then
  showLights = bit.bor(showLights, bit.lshift(1, 11))
end

-- Бит 12 (0x1000): Перегрев ОЖ > 110 °C (OVERHEAT)
if (electrics.values.watertemp or 0) > 110 then
  showLights = bit.bor(showLights, bit.lshift(1, 12))
end
