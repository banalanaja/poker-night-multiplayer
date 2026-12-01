-- Runs before the original system loads PersistentData.lua and its startup SyncData.
local installation=dofile("PNM_InstallConfig.lua")
local json=dofile("PNM_Json.lua")
local session=dofile("PNM_Session.lua")
local function read(name)
  local file=io.open(installation.directory .. "/" .. name,"rb");if not file then return nil end
  local text=file:read(65537);file:close();if not text or #text>65536 then return nil end
  local ok,value=pcall(json.decode,text);if ok then return value end
end
local config=read("session-config.json")
if type(config)~="table" or type(config.sessionId)~="string" or (config.role~="host" and config.role~="client") then return end
if not session.isActive(config.sessionId,read) then
  local latest=read("session-config.json")
  if type(latest)=="table" and latest.sessionId==config.sessionId then session.clearPrivateFiles(installation.directory) end
  return
end
local function isSoloProgress(resource)
  if type(resource)~="string" then return false end
  local name=resource:lower():gsub("\\","/")
  return name=="persistent.prop" or name:sub(-16)=="/persistent.prop"
end
local create=Create
if type(create)=="function" then
  Create=function(resource,...)
    if isSoloProgress(resource) then return false end
    return create(resource,...)
  end
end
local save=Save
if type(save)=="function" then
  Save=function(resource,...)
    if isSoloProgress(resource) then return end
    return save(resource,...)
  end
end
if type(SavePrefs)=="function" then SavePrefs=function() end end
PNM_BootGuardActive=true
