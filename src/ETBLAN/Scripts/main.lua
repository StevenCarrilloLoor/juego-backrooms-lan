-- Escape the Backrooms LAN 0.3.1 / probado en las builds de Steam 24997718 (1.4.0) y 27108562 (1.6.0).
-- Menu aditivo; transporte IP nativo del motor. Sin emulacion de Steam/EOS ni parche del ejecutable.
--
-- Mecanismo principal (0.2.0): la opcion de URL 'bIsLanMatch'. UNetDriverEOS::InitListen se degrada
-- a IpNetDriver cuando la URL la lleva, y la opcion viaja dentro de la URL, asi que sobrevive al
-- ServerTravel. No toca estructuras del motor y no hay nada que restaurar.
-- El swap de NetDriverDefinitions queda como respaldo manual (config.txt: swap=1). Si se usa, se
-- editan EN SITIO los dos campos de la unica entrada: jamas Add/Remove/Empty (FNamedNetDriver
-- guarda un puntero crudo al elemento del array).
--
-- Un solo bucle de sondeo y ningun trabajo diferido dentro de otro callback diferido: este build del
-- cargador es anterior al arreglo del crash por acciones diferidas solapadas.

local UE = require('UEHelpers')
local VERSION = '0.3.1'
local root = debug.getinfo(1, 'S').source:gsub('^@', ''):gsub('\\', '/'):match('^(.*)/Scripts/main%.lua$')

-- auto = 'host' | 'join' arranca la accion sola tras autoEspera segundos: sirve para probar dos
-- instancias sin que nadie pulse nada. Vacio en la version que se reparte.
local CONFIG = { puerto = 7777, jugadores = 4, swap = false, diagnostico = false, auto = nil, autoEspera = 5 }
local state = { busy = false, lan = false, original = {}, hooks = false, pendiente = nil, tick = 0, tareas = {} }
local buttonClass = '/Game/NebulaLobbyUI/UI/UI_Lobby/UI_MainMenu_Button.UI_MainMenu_Button_C'

local function log(s) print('[ETBLAN] ' .. tostring(s) .. '\n') end
local function valid(o) return o ~= nil and o:IsValid() end
local function programar(segundos, fn)
  local tick = state.tick + math.max(1, math.ceil(segundos))
  state.tareas[tick] = state.tareas[tick] or {}
  table.insert(state.tareas[tick], fn)
end

local function leerConfig()
  local f = io.open(root .. '/config.txt', 'r')
  if not f then return end
  for linea in f:lines() do
    local k, v = linea:match('^%s*(%w+)%s*=%s*(%S+)%s*$')
    if k == 'puerto' then CONFIG.puerto = tonumber(v) or CONFIG.puerto end
    if k == 'jugadores' then CONFIG.jugadores = tonumber(v) or CONFIG.jugadores end
    if k == 'swap' then CONFIG.swap = (v == '1' or v == 'true') end
    if k == 'diagnostico' then CONFIG.diagnostico = (v == '1' or v == 'true') end
    if k == 'auto' then CONFIG.auto = v end
    if k == 'autoespera' then CONFIG.autoEspera = tonumber(v) or CONFIG.autoEspera end
  end
  f:close()
  if CONFIG.puerto % 1 ~= 0 or CONFIG.puerto < 1024 or CONFIG.puerto > 65535 then CONFIG.puerto = 7777 end
  CONFIG.jugadores = math.max(1, math.min(4, math.floor(CONFIG.jugadores)))
  CONFIG.autoEspera = math.max(1, math.min(60, CONFIG.autoEspera))
  if CONFIG.auto ~= 'host' and CONFIG.auto ~= 'join' then CONFIG.auto = nil end
end

-- Rangos admitidos: 10/8, 127/8, 172.16-31, 192.168/16, 100.64-100.127 (Tailscale) y 26/8 (Radmin).
local function endpoint(s)
  if type(s) ~= 'string' or #s > 64 then return nil end
  s = s:match('^%s*(.-)%s*$'):lower()
  if s == 'localhost' then s = '127.0.0.1' end
  s = s:gsub('^localhost:', '127.0.0.1:')
  local ip, p = s:match('^(%d+%.%d+%.%d+%.%d+):(%d+)$')
  if not ip then ip = s:match('^(%d+%.%d+%.%d+%.%d+)$'); p = tostring(CONFIG.puerto) end
  if not ip then return nil end
  local a, b, c, d = ip:match('^(%d+)%.(%d+)%.(%d+)%.(%d+)$')
  a, b, c, d, p = tonumber(a), tonumber(b), tonumber(c), tonumber(d), tonumber(p)
  if not p or p < 1 or p > 65535 or a > 255 or b > 255 or c > 255 or d > 255 then return nil end
  local privada = a == 10 or a == 127 or a == 26
    or (a == 172 and b >= 16 and b <= 31)
    or (a == 192 and b == 168)
    or (a == 100 and b >= 64 and b <= 127)
  if not privada then return nil end
  return string.format('%d.%d.%d.%d:%d', a, b, c, d, p), p
end

local function readAddress()
  local f = io.open(root .. '/server.txt', 'r')
  if not f then return '127.0.0.1:' .. CONFIG.puerto end
  local s = f:read(64); f:close()
  s = endpoint(s or '')
  -- 127.0.0.1 es este mismo PC: vale el puerto de config.txt, no el que tenia cuando se guardo.
  if not s or s:find('^127%.') then return '127.0.0.1:' .. CONFIG.puerto end
  return s
end

local function status(s) if valid(state.status) then state.status:SetText(FText(s)) end; log(s) end

-- Respaldo manual. Edita en sitio la unica entrada; nunca cambia el tamano del array.
local function driver(enable)
  local engine = FindFirstOf('GameEngine')
  assert(valid(engine), 'Motor no disponible')
  local found = false
  engine.NetDriverDefinitions:ForEach(function(i, v)
    local d = v:get()
    if d.DefName:ToString() == 'GameNetDriver' then
      found = true
      if enable then
        if not state.original.class then
          state.original.class = d.DriverClassName:ToString()
          state.original.fallback = d.DriverClassNameFallback:ToString()
          local f = io.open(root .. '/netdef.txt', 'w')
          if f then f:write(state.original.class .. '\n' .. state.original.fallback .. '\n'); f:close() end
          log('NetDriver original: ' .. state.original.class .. ' / ' .. state.original.fallback)
        end
        d.DriverClassName = FName('OnlineSubsystemUtils.IpNetDriver')
        d.DriverClassNameFallback = FName('OnlineSubsystemUtils.IpNetDriver')
      elseif state.original.class then
        d.DriverClassName = FName(state.original.class)
        d.DriverClassNameFallback = FName(state.original.fallback)
      end
    end
  end)
  assert(found, 'GameNetDriver no encontrado')
end

-- Recupera de disco el valor original si una recarga en caliente borro el estado Lua.
local function recuperarOriginal()
  if state.original.class then return end
  local f = io.open(root .. '/netdef.txt', 'r')
  if not f then return end
  local clase = f:read('*l'); local fallback = f:read('*l'); f:close()
  if clase and fallback then state.original.class = clase; state.original.fallback = fallback end
end

local function contar(array)
  local n = 0
  pcall(function() array:ForEach(function() n = n + 1 end) end)
  return n
end

-- Lo que decide si el proyecto es viable: que tras el viaje al mapa de juego siga habiendo
-- un IpNetDriver escuchando y los clientes sigan conectados.
local function verificar(etiqueta)
  if not CONFIG.diagnostico then return end
  local ok, err = pcall(function()
    local world = UE.GetWorld()
    if not valid(world) then return end
    log(etiqueta .. ' mundo=' .. world:GetFullName())
    -- OJO: NetDriverEOS HEREDA de IpNetDriver, asi que FindFirstOf('IpNetDriver') tambien lo
    -- encuentra. Para saber si el transporte es IP de verdad hay que mirar la CLASE real.
    local nd = world.NetDriver
    if valid(nd) then
      local clase = 'desconocida'
      pcall(function() clase = nd:GetClass():GetFullName() end)
      log(etiqueta .. ' NetDriver=' .. nd:GetFullName())
      log(etiqueta .. ' clase=' .. tostring(clase) .. ' (EOS puede transportar IP; confirmar socket y conexion)')
      log(etiqueta .. ' conexiones=' .. contar(nd.ClientConnections))
    else
      log(etiqueta .. ' no hay NetDriver activo')
    end
    local gs = world.GameState
    if valid(gs) then log(etiqueta .. ' jugadores=' .. contar(gs.PlayerArray)) end
    local gm = world.AuthorityGameMode
    if valid(gm) then
      log(etiqueta .. ' GM=' .. gm:GetFullName())
      local sesion = gm.GameSession
      if valid(sesion) then log(etiqueta .. ' MaxPlayers=' .. tostring(sesion.MaxPlayers)) end
      log(etiqueta .. ' bUseSeamlessTravel=' .. tostring(gm.bUseSeamlessTravel))
    end
  end)
  if not ok then log('verificar: ' .. tostring(err)) end
end

-- El aviso se guarda para repintarlo: al rendirse, el juego rehace el menu y el panel nuevo saldria sin el.
local function avisarFallo(intento)
  state.busy = false; state.intento = nil
  state.aviso = intento.host and ('No se abrio la sala. Puede que otro programa ya use el puerto UDP ' .. intento.port .. '.')
    or 'No se pudo entrar. Revisa la IP, la VPN, la version del juego y el cortafuegos del anfitrion.'
  status(state.aviso)
end

local function start(host)
  if state.busy or not valid(state.menu) or not state.menu:IsInViewport() then return end
  -- La sala se crea siempre en el puerto de config.txt, el que anuncia el panel; la caja es la direccion a la que unirse.
  local address, port = nil, CONFIG.puerto
  if not host then
    address, port = endpoint(state.address:GetText():ToString())
    if not address then status('Usa una IP LAN/VPN valida: 10.x.x.x:' .. CONFIG.puerto); return end
    local f = io.open(root .. '/server.txt', 'w'); if f then f:write(address .. '\n'); f:close() end
    state.address:SetText(FText(address))
  end
  local intento = { host = host, port = port }; state.intento = intento; state.aviso = nil
  state.busy = true
  status(host and 'Creando sala LAN...' or ('Conectando a ' .. address .. '...'))
  local ok, err = pcall(function()
    if CONFIG.swap then driver(true); state.lan = true end
    local gi = UE.GetGameInstance()
    if host then
      -- No cambiar silenciosamente a 7778 si otro proceso ya ocupa el puerto.
      for _, path in ipairs({'/Script/OnlineSubsystemEOS.Default__NetDriverEOS', '/Script/OnlineSubsystemUtils.Default__IpNetDriver'}) do
        local d=StaticFindObject(path)
        if valid(d) then
          state.portDefaults=state.portDefaults or {}
          if state.portDefaults[path]==nil then state.portDefaults[path]=d.MaxPortCountToTry end
          d.MaxPortCountToTry=0
        end
      end
      gi.MaxPlayers = CONFIG.jugadores
      gi.IsPrivateGame = true
      -- '?port=' es inerte en OpenLevel: el puerto solo sale de la sintaxis ':puerto/Mapa'.
      local mapa = '/Game/Maps/Lobby'
      if port ~= 7777 then mapa = ':' .. port .. mapa end
      local opciones = 'listen?bIsLanMatch?MaxPlayers=' .. CONFIG.jugadores
      log('HOST url=' .. mapa .. '?' .. opciones)
      UE.GetGameplayStatics():OpenLevel(UE.GetWorld(), FName(mapa), true, opciones)
    else
      log('JOIN url=' .. address)
      UE.GetGameplayStatics():OpenLevel(UE.GetWorld(), FName(address), true, '')
    end
  end)
  if not ok then state.busy = false; status('Error LAN: ' .. tostring(err)); return end
  programar(4, function() verificar(host and '[LAN HOST]' or '[LAN JOIN]') end)
  programar(15, function()
    -- Solo si es este intento y no llego a salir del menu: quien entro y volvio enseguida no vio ningun fallo.
    if state.intento == intento and valid(state.menu) and state.menu:IsInViewport() then
      avisarFallo(intento)
    end
  end)
end

local function make(class, outer)
  local o = StaticConstructObject(StaticFindObject('/Script/UMG.' .. class), outer)
  assert(valid(o), 'No se pudo crear ' .. class); return o
end

local function label(outer, text, size)
  local o = make('TextBlock', outer)
  o:SetText(FText(text))
  o:SetColorAndOpacity({ SpecifiedColor = { R = 0.95, G = 0.94, B = 0.86, A = 1 }, ColorUseRule = 0 })
  local font = o.Font; font.Size = size; o:SetFont(font); o:SetAutoWrapText(true); return o
end

local function sized(outer, child, w, h)
  local b = make('SizeBox', outer)
  b:SetWidthOverride(w); if h then b:SetHeightOverride(h) end
  b:AddChild(child); return b
end

local function add(menu)
  assert(valid(menu.NavMenuNew) and valid(menu.PlayGameButton), 'El menu de esta version no es compatible')
  local outer = menu.PlayGameButton:GetOuter()
  local column = make('VerticalBox', outer)
  local function row(widget, gap)
    local slot = column:AddChildToVerticalBox(widget)
    slot:SetPadding({ Left = 0, Top = 0, Right = 0, Bottom = gap or 10 })
  end
  row(label(outer, 'JUGAR POR LAN / VPN', 22), 10)
  row(label(outer, 'Crea una sala o introduce la IP del anfitrion.\nTodos deben tener la misma version del juego y del mod.', 14), 14)
  local input = make('EditableTextBox', outer)
  input:SetHintText(FText('IP del anfitrion:' .. CONFIG.puerto))
  input:SetText(FText(readAddress()))
  -- EditableTextBox en UE4.27 no expone SetStyle: se configura antes de construir Slate.
  input.WidgetStyle.Font.Size=16
  input.SelectAllTextWhenFocused = true
  row(sized(outer, input, 370, 42), 12)
  local lib = StaticFindObject('/Script/UMG.Default__WidgetBlueprintLibrary')
  local function button(text)
    local b = lib:Create(UE.GetWorld(), menu.PlayGameButton:GetClass(), UE.GetPlayerController())
    assert(valid(b) and valid(b.Txt_Name), 'Plantilla de boton no compatible')
    b.Name = FText(text); b.Txt_Name:SetText(FText(text)); b.bEnable = true
    b.WidgetSizeBox:SetWidthOverride(370); b.WidgetSizeBox:SetHeightOverride(48)
    b.WidgetSize = {X=370,Y=48}
    local font=b.Txt_Name.Font; font.Size=19; b.Txt_Name:SetFont(font)
    local box=sized(outer,b,370,48); box:SetClipping(1)
    row(box, 8); return b
  end
  local host = button('CREAR SALA LAN  [F7]')
  local join = button('UNIRSE POR IP  [F8]')
  local info = label(outer, 'PC - hasta ' .. CONFIG.jugadores .. ' jugadores - UDP ' .. CONFIG.puerto ..
    '\nElige tu guardado en el lobby.\nAmigos: usa la IP de la VPN, no 127.0.0.1.\nMod ' .. VERSION, 13)
  row(info, 0)
  local border = make('Border', outer)
  border:SetBrushColor({ R = 0.025, G = 0.028, B = 0.023, A = 0.92 })
  border:SetPadding({ Left = 22, Top = 22, Right = 22, Bottom = 22 })
  border:SetContent(column)
  -- Alineacion 3 = derecha: asi el panel no tapa los botones del menu del juego.
  local slot = menu.Overlay_MainMenu:AddChildToOverlay(sized(outer, border, 414, nil))
  slot:SetHorizontalAlignment(3); slot:SetVerticalAlignment(2)
  slot:SetPadding({ Left = 0, Top = 0, Right = 70, Bottom = 0 })
  state.menu = menu; state.address = input; state.host = host; state.join = join
  state.status = info; state.panel = border; state.busy = false
  if not state.hooks then
    -- El hook solo marca la intencion; el trabajo lo hace el bucle en el siguiente tick.
    RegisterHook(buttonClass .. ':OnMouseButtonUp', function(context)
      local self = context:get()
      if valid(state.host) and self:GetAddress() == state.host:GetAddress() then state.pendiente = true end
      if valid(state.join) and self:GetAddress() == state.join:GetAddress() then state.pendiente = false end
    end)
    state.hooks = true
  end
  log('Menu LAN listo (' .. VERSION .. ').')
  if state.intento then avisarFallo(state.intento) -- volvio al menu sin haber entrado: se avisa ya
  elseif state.aviso then status(state.aviso) end
end

leerConfig()
recuperarOriginal()

RegisterKeyBind(Key.F7, function() state.pendiente = true end)
RegisterKeyBind(Key.F8, function() state.pendiente = false end)

-- Instrumentacion del viaje lobby -> mapa de juego: es la prueba que decide si esto es viable.
if CONFIG.diagnostico then
  pcall(function()
    RegisterLoadMapMPPostHook(function(NewURL, NewWorld)
      local ok, texto = pcall(function() return tostring(NewURL:get()) end)
      if not ok then ok, texto = pcall(function() return tostring(NewURL) end) end
      log('[VIAJE] URL=' .. (ok and texto or '?'))
      programar(3, function() verificar('[VIAJE]') end)
    end)
  end)
end

-- Dejar de programar trabajo cuando el juego inicia su cierre normal.
RegisterHook('/Script/Engine.KismetSystemLibrary:QuitGame', function() state.stopped=true end)

local ocupado = false
LoopAsync(1000, function()
  if state.stopped then return true end
  if ocupado then return end
  ocupado = true
  ExecuteInGameThread(function()
    if state.stopped then ocupado=false; return end
    local ok, err = pcall(function()
      state.tick = state.tick + 1
      local tarea = state.tareas[state.tick]
      if tarea then
        state.tareas[state.tick] = nil
        for _, fn in ipairs(tarea) do fn() end
      end

      local world = UE.GetWorld()
      if not valid(world) then return end
      local enMenu = world:GetFullName():find('/Game/Maps/MainMenuMap.', 1, true) ~= nil
      if enMenu then
        -- Tras desconectar puede seguir vivo el menu anterior hasta la siguiente GC.
        -- FindFirstOf devuelve ese objeto oculto y deja el nuevo menu sin panel.
        local menu=nil
        for _, candidate in ipairs(FindAllOf('W_MainMenu_C') or {}) do
          if valid(candidate) and candidate:IsInViewport() then menu=candidate; break end
        end
        if valid(menu) and menu:IsInViewport() then
          if not state.busy and state.portDefaults then
            for path,value in pairs(state.portDefaults) do
              local d=StaticFindObject(path); if valid(d) then d.MaxPortCountToTry=value end
            end
            state.portDefaults=nil
          end
          if state.lan and not state.busy then driver(false); state.lan = false end
          if not valid(state.menu) or menu:GetAddress() ~= state.menu:GetAddress() then
            state.busy = false
            if state.lan then driver(false); state.lan = false end
            add(menu)
          end
        end
      else
        state.busy = false
        -- Fuera del menu y con red activa: entro. Con el puerto ocupado el motor pisa el lobby sin red y vuelve al menu.
        if (state.intento or state.aviso) and valid(world.NetDriver) then state.intento = nil; state.aviso = nil end
        state.menu=nil; state.address=nil; state.host=nil; state.join=nil; state.status=nil; state.panel=nil
      end

      if CONFIG.auto and not state.autoHecho and valid(state.menu) and state.menu:IsInViewport() then
        state.autoHecho = true
        log('[AUTO] ' .. CONFIG.auto .. ' en ' .. CONFIG.autoEspera .. ' s')
        programar(CONFIG.autoEspera, function() state.pendiente = (CONFIG.auto == 'host') end)
      end

      if state.pendiente ~= nil then
        local host = state.pendiente
        state.pendiente = nil
        start(host)
      end
    end)
    if not ok and tostring(err) ~= state.lastError then log(err); state.lastError = tostring(err) end
    ocupado = false
  end)
end)

log('Cargado ' .. VERSION .. '. El modo online oficial no se toca hasta elegir LAN.')
