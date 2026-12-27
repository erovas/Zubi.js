(_ => {
    'use strict';

    const NAME = 'Zubi';
    const UID = '___UID___';
    const PLUGINS = 'Plugins';

    if(window[NAME])
        return;

    // ---- Token ----
    const metaToken = document.querySelector('meta[name="bridge-token"]');
    const metaOrigin = document.querySelector('meta[name="bridge-origin"]');
    let TOKEN = metaToken?.content;
    let ORIGIN = metaOrigin?.content;
    let HOST = location.host;

    if(ORIGIN){
        const url = new URL(ORIGIN);
        HOST = url.host;
    }

    // Es desde otra pagina
    if(!TOKEN && location.hash){
        const query = location.hash.split('?')[1] || '';
        const params = new URLSearchParams(query);
        TOKEN = params.get('token');
        ORIGIN = params.get('origin');
        const url = new URL(ORIGIN);
        HOST = url.host;
    }

    if (!TOKEN){
        TOKEN = sessionStorage.getItem('bridge_token');
        ORIGIN = sessionStorage.getItem('bridge_origin');
        const url = new URL(ORIGIN);
        HOST = url.host;
    }

    if (!TOKEN) {
        console.error(`[${NAME}] without token.`);
        return;
    }

    sessionStorage.setItem('bridge_token', TOKEN);
    sessionStorage.setItem('bridge_origin', ORIGIN);

    // ---- WebSocket ----
    const wsUrl = `ws://${HOST}/ws?token=${encodeURIComponent(TOKEN)}`;
    
    /**
     * Map<"UID Instance", Proxy>> 
     * @type {Map<string, Proxy>} 
    */
    const PluginInstances = new Map();

    class NativeBridge {

        /** @type {string} */
        #url;
        /** @type {WebSocket} */
        #ws;
        /** @type {Number} */
        #nextId;
        /** @type {Map<Number, Promise>} */
        #pending;
        /**
         * Map<"UID Instance", Map<"EventName", Set<{...}>>> 
         * @type {Map<string, Map<string, Set<{ listener: Function, raw: Function, options: Any }>>>} 
        */
        #instanceEvents;
        /**
         * Map<"UID Instance", Set<"EventName">> 
         * @type {Map<string, Set<string>>} 
        */
        #subscribedEvents;
        /** @type {Promise} */
        #connectPromise;

        /**
         * 
         * @param {string} url 
         */
        constructor(url) {
            this.#url = url;
            this.#nextId = 1;
            this.#pending = new Map();
            this.#instanceEvents = new Map();
            this.#subscribedEvents = new Map();
            this.#connectPromise = this.#connect();
        }

        #connect() {
            return new Promise((resolve, reject) => {
                const ws = new WebSocket(this.#url);
                this.#ws = ws;

                ws.addEventListener('open', () => {
                    console.log(`[${NAME}] Connected`);
                    resolve();
                });

                ws.addEventListener('message', (e) => this.#onMessage(e));

                ws.addEventListener('error', () => {
                    if (ws.readyState !== WebSocket.OPEN) 
                        reject(new Error('WebSocket error'));
                });

                ws.addEventListener('close', () => {
                    console.warn(`[${NAME}] Disconnected`);
                    
                    for (const [, entry] of this.#pending) 
                        entry.reject(new Error('Connection closed'));
                    
                    this.#pending.clear();
                });
            });
        }

        #onMessage(event) {
            let msg;
            try { msg = JSON.parse(event.data); }
            catch { return; }

            if(msg.LiveReload)
                location.reload();

            // Disparo de evento de C# para JS
            if (msg.event) {
                if (msg.uid)
                    this.DispatchInstanceEvent(msg.uid, msg.event, this.#convertValue(msg.data));
                return;
            }

            const entry = this.#pending.get(msg.id);

            if (!entry)
                return;

            // Descarga de datos por trozos
            if (msg.chunk !== undefined) {
                if (entry.onChunk) {
                    const raw = atob(msg.chunk);
                    const bytes = new Uint8Array(raw.length);
                    
                    for (let i = 0; i < raw.length; i++) 
                        bytes[i] = raw.charCodeAt(i);

                    entry.chain = entry.chain
                        .then(() => entry.onChunk(bytes))
                        .catch((err) => {
                            this.#pending.delete(msg.id);
                            this.#ws.send(JSON.stringify({ id: msg.id, cancel: true }));
                            entry.reject(err);
                        });
                }
                return;
            }

            // Eliminar registro tarea (llamada de metodo/propiedad C# desde JS)
            this.#pending.delete(msg.id);

            // Fin de descarga de datos por trozos
            if (msg.end) { 
                entry.resolve(msg.result); 
                return; 
            }
            
            // Error al llamar metodo/propiedad
            if (msg.error) {
                const err = new Error(msg.error.message || 'RPC error');
                const uid = msg.error.uid;
                err.code = msg.error.code;
                // Es una instancia ya liberada
                if(uid && err.code === 'EOBJDISP' && PluginInstances.has(uid)){
                    this.ClearInstanceEvents(uid);
                    PluginInstances.delete(uid);
                }
                entry.reject(err);
                return;
            }

            // Valor de retorno C#, OK
            entry.resolve(this.#convertValue(msg.result));
        }

        /**
         * Varificar si lo que viene de C# es un plugin, retornar el Proxy si lo es.
         * @param {any} obj 
         * @returns 
         */
        #convertValue(obj){
            if(obj && obj[UID]){
                const uid = obj[UID];

                if(PluginInstances.has(uid))
                    return PluginInstances.get(uid);
                else {
                    const instance = MakePluginProxy(uid);
                    PluginInstances.set(uid, instance);
                    return instance;
                }
            }

            return obj;
        }

        /**
         * Llamar a un método/getter/setter de una instancia de una clase en C#
         * @param {string} uid - UID de la instancia del plugin.
         * @param {string} method - Nombre método/getter/setter del plugin que se quiere llamar.
         * @param {object[]} args - Parametros que se le pasan al método/getter/setter.
         * @returns 
         */
        async Call(uid, method, args) {
            await this.#connectPromise;

            // Último argumento puede ser opts: { signal, onChunk }
            let opts = null;
            if (args.length > 0) {
                const last = args[args.length - 1];
                if (last && typeof last === 'object' && !Array.isArray(last)
                    && ('signal' in last || 'onChunk' in last)) {
                    opts = last;
                    args = args.slice(0, -1);
                }
            }

            const id = this.#nextId++;
            return new Promise((resolve, reject) => {
                const entry = { 
                    resolve, 
                    reject, 
                    onChunk: opts?.onChunk,
                    chain: Promise.resolve(),
                };
                this.#pending.set(id, entry);

                if (opts?.signal) {
                    if (opts.signal.aborted) {
                        this.#pending.delete(id);
                        reject(new DOMException('Aborted', 'AbortError'));
                        return;
                    }
                    opts.signal.addEventListener('abort', () => {
                        this.#pending.delete(id);
                        try { this.#ws.send(JSON.stringify({ id, cancel: true })); } 
                        catch { }
                        reject(new DOMException('Aborted', 'AbortError'));
                    }, { once: true });
                }

                try {
                    this.#ws.send(JSON.stringify({ uid, id, method, params: args }));
                } catch (e) {
                    this.#pending.delete(id);
                    reject(e);
                }
            });
        }

        /**
         * 
         * @param {string} uid - UID de la instancia del plugin.
         * @param {string} type - Nombre del evento.
         * @param {Function} listener - Manejador JS enlazado.
         * @param {Function} rawListener - Manejador JS original.
         * @param {*} options 
         */
        AddInstanceListener(uid, type, listener, rawListener, options) {
            let events = this.#instanceEvents.get(uid);
            if (!events) { 
                events = new Map(); 
                this.#instanceEvents.set(uid, events); 
            }

            let handlers = events.get(type);
            if (!handlers) { 
                handlers = new Set(); 
                events.set(type, handlers); 
            }

            handlers.add({ listener, raw: rawListener, options });
        }

        /**
         * 
         * @param {string} uid - UID de la instancia del plugin.
         * @param {string} type - Nombre del evento.
         * @param {Function} rawListener - Manejador JS original del evento.
         * @returns 
         */
        RemoveInstanceListener(uid, type, rawListener) {
            const events = this.#instanceEvents.get(uid);
            if (!events) 
                return;

            const handlers = events.get(type);
            if (!handlers) 
                return;

            for (const entry of [...handlers]) {
                if (entry.raw === rawListener)
                    handlers.delete(entry);
            }

            // Si ya no queda nadie escuchando este evento, damos de baja en C#
            if (!handlers.size) {
                events.delete(type);

                const subs = this.#subscribedEvents.get(uid);
                if (subs && subs.has(type)) {
                    subs.delete(type);
                    this.Call('Plugins', 'UnsubscribeEvents', [uid, type]).catch(() => { });
                }
            }

            if (!events.size) this.#instanceEvents.delete(uid);
        }

        /**
         * 
         * @param {string} uid - UID de la instancia del plugin.
         * @param {string} type - Nombre del evento.
         * @param {*} detail 
         * @returns 
         */
        DispatchInstanceEvent(uid, type, detail) {
            const events = this.#instanceEvents.get(uid);
            if (!events) 
                return;

            const handlers = events.get(type);
            if (!handlers || !handlers.size) 
                return;

            const ev = new CustomEvent(type, { detail });
            const self = PluginInstances.get(uid) || null;

            for (const entry of [...handlers]) {
                try {
                    entry.listener.call(self, ev);
                    if (entry.options?.once) 
                        handlers.delete(entry);
                } catch (err) {
                    setTimeout(() => { throw err; });
                }
            }

            if (!handlers.size) 
                events.delete(type);
        }

        /**
         * Devuelve la promesa del SubscribeEvents (idempotente por uid+type)
         * @param {string} uid - UID Plugin instance
         * @param {string} type - Event name
         * @returns 
         */
        EnsureSubscribed(uid, type) {
            let subs = this.#subscribedEvents.get(uid);
            if (!subs) { 
                subs = new Set(); 
                this.#subscribedEvents.set(uid, subs); 
            }

            if (subs.has(type))
                return Promise.resolve();

            return this.Call('Plugins', 'SubscribeEvents', [uid, type])
                .then(() => { subs.add(type); })
                .catch((err) => {
                    console.error(`[${NAME}] SubscribeEvents falló (${uid}:${type})`, err);
                    throw err;
                });
        }

        /**
         * Al hacer Dispose del plugin, se da de baja todo en C# y limpiamos
         * @param {string} uid 
         */
        ClearInstanceEvents(uid) {
            const subs = this.#subscribedEvents.get(uid);
            if (subs) {
                for (const type of [...subs]) {
                    this.Call('Plugins', 'UnsubscribeEvents', [uid, type]).catch(() => { });
                }
                this.#subscribedEvents.delete(uid);
            }
            this.#instanceEvents.delete(uid);
        }

    }

    const Bridge = new NativeBridge(wsUrl);

    /**
     * 
     * @param {string} uid 
     * @returns 
     */
    function MakePluginProxy(uid) {
        return new Proxy({}, {
            get(_, method) {

                if (typeof method !== 'string') 
                    return undefined;

                switch (method) {
                    case 'then':
                    case 'catch':
                    case 'finally':
                        return undefined;
                
                    case 'UID':
                        return uid;

                    case 'AddEventListener':
                        return (type, listener, options) => {
                            const cb = typeof listener === 'function'
                                ? listener
                                : (listener && typeof listener.handleEvent === 'function'
                                    ? listener.handleEvent.bind(listener)
                                    : null);

                            if (!cb) 
                                throw new TypeError('listener inválido');

                            Bridge.AddInstanceListener(uid, type, cb, listener, options || {});
                            return Bridge.EnsureSubscribed(uid, type);
                        };

                    case 'RemoveEventListener':
                        return (type, listener) => {
                            Bridge.RemoveInstanceListener(uid, type, listener);
                        };

                    case 'DispatchEvent':
                        return (event) => {
                            Bridge.DispatchInstanceEvent(uid, event.type, event.detail);
                            return true;
                        };
                    case 'Dispose':
                        return async (...args) => {
                            try {
                                return await Bridge.Call(uid, method, args);
                            } finally {
                                Bridge.ClearInstanceEvents(uid);
                                PluginInstances.delete(uid);
                            }
                        };
                    case 'toJSON':
                        return () => ({ [UID]: uid });
                }

                const callable = (...args) => Bridge.Call(uid, method, args);
                callable.then = (onFulfilled, onRejected) => Bridge.Call(uid, method, []).then(onFulfilled, onRejected);

                return callable;
            },
            set(_, prop, value) {
                if (typeof prop !== 'string') 
                    return false;

                switch (prop) {
                    case 'then':
                    case 'catch':
                    case 'finally':
                        return false;

                    case 'UID':
                        return false;

                    case 'AddEventListener':
                    case 'RemoveEventListener':
                    case 'DispatchEvent':
                    case 'Dispose':
                        return false;

                    default:
                        Bridge.Call(uid, prop, [value]);
                        return true;
                }
            },
        });
    }

    const PluginsApi = {
        get Loaded(){
            return Bridge.Call(PLUGINS, 'Loaded', []);
        },
        async GetInstance(uid) {
            if(PluginInstances.has(uid))
                return PluginInstances.get(uid);

            await Bridge.Call(PLUGINS, 'GetInstance', [uid]);
            const instance = MakePluginProxy(uid);
            PluginInstances.set(uid, instance);
            return instance;
        },
        GetDescription(pluginName){
            return Bridge.Call(PLUGINS, 'GetDescription', [pluginName]);
        },
        Load(pluginPath){
            return Bridge.Call(PLUGINS, 'Load', [pluginPath]);
        },
        LoadFrom(folderPath = null){
            return Bridge.Call(PLUGINS, 'LoadFrom', [folderPath]);
        },
        NewInstance(pluginName, ...args){
           return Bridge.Call(PLUGINS, 'NewInstance', [pluginName, args]);
        },
        Unload(pluginName){
            return Bridge.Call(PLUGINS, 'Unload', [pluginName]);
        },
        ClearAll(){
            return Bridge.Call(PLUGINS, 'DisposeAll', [pluginName]);
        },
        Navigate(url){
            const u = new URL(url);
            if (u.origin !== location.origin) 
                u.hash = `zubi?${new URLSearchParams({ token: TOKEN, origin: ORIGIN })}`
            
            location.href = u.toString();
        }
    }

    Object.defineProperty(window, NAME, {
        get: () => PluginsApi
    });

    console.log(`[${NAME}] Ready`);
})();