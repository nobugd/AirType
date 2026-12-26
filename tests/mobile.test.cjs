const test = require('node:test');
const assert = require('node:assert/strict');
const vm = require('node:vm');
const fs = require('node:fs');
const source = fs.readFileSync(__dirname + '/../src/PhoneInput/mobile/app.js', 'utf8');
const tick = () => new Promise(resolve => setImmediate(resolve));

function phone() {
  const dom = {}, requests = [], timers = new Map(), intervals = new Map();
  let id = 0;
  function el(name) {
    if (dom[name]) return dom[name];
    const attrs = {}, ev = {}, cl = new Set();
    return dom[name] = {
      hidden: true, style: {}, value: '', focus() {}, select() {}, setSelectionRange() {},
      replaceChildren() {}, appendChild() {}, showModal() { this.open = true; }, close() { this.open = false; },
      classList: { contains: k => cl.has(k), toggle: (k,b) => b ? cl.add(k) : cl.delete(k),
        add: k => cl.add(k), remove: k => cl.delete(k) },
      addEventListener(k,f) { (ev[k] ??= []).push(f); },
      fire(k,e) { for (const f of ev[k] || []) f({preventDefault() {}, ...e}); },
      getAttribute: k => attrs[k], setAttribute: (k,v) => attrs[k]=v, removeAttribute: k => delete attrs[k],
      hasAttribute: k => k in attrs, getElementById: el, querySelector: el, createElement: el
    };
  }
  const window = el('window'), document = el('document');
  window.location = {search:'?t=fake'};
  window.innerHeight = 800;
  document.hidden = el('shell').hidden = false;
  const res = (obj={ok:true},status=200) => ({status,ok:status===200,json:async()=>obj});
  function fetch(url,{body,headers:h}) {
    if (url==='/api/ping') return Promise.resolve(res());
    return new Promise((done,fail)=>requests.push({body,h,fail,ack:(...args)=>done(res(...args))}));
  }
  function add(m,f,d) { m.set(++id,{f,d}); return id; }
  vm.runInNewContext(source,{window,document,navigator:{},fetch,URLSearchParams,
    setTimeout:(f,d)=>add(timers,f,d),clearTimeout:k=>timers.delete(k),
    setInterval:(f,d)=>add(intervals,f,d),clearInterval:k=>intervals.delete(k)});
  el('choice').setAttribute('data-mode','live');
  return {el,requests,input(v){el('text').value=v;el('text').fire('input');},draft:()=>el('text').value,
    submit:()=>el('composer').fire('submit'), enter:()=>el('text').fire('keydown',{key:'Enter'}),
    live(){el('modeToggle').fire('click');el('modeSheet').fire('click',{target:el('choice')});},
    flush(){for(const [i,t] of [...timers]) if(t.d<=250 && timers.delete(i)) t.f();},
    deadline(){for(const [i,t] of [...timers]) if(t.d===220 && timers.delete(i)) t.f();},
    heartbeat(){for(const t of intervals.values()) t.f();}};
}
async function synced(v='甲') {
  const a=phone(); await tick(); a.input(v); a.live(); a.flush();
  a.requests[0].ack({ok:true,version:1}); await tick(); return a;
}
test('click delivery detaches the next draft immediately',async()=>{
  const p=phone();await tick();p.input('甲');p.submit();assert.equal(p.draft(),'');
  p.input('乙');p.requests[0].ack();await tick();p.submit();
  assert.deepEqual(p.requests.map(x=>x.body),['甲','乙']);
});
test('focus loss preserves the latest edit',async()=>{
  const p=await synced();p.input('甲乙');p.flush();p.input('甲乙丙');
  p.requests[1].ack({ok:true,ended:true});await tick();assert.equal(p.draft(),'甲乙丙');
});
test('unchanged heartbeat never sends body',async()=>{
  const p=await synced('文'.repeat(10000));p.heartbeat();assert.equal(p.requests[1].body,'');
});
test('Enter freezes the draft even when a live patch is pending',async()=>{
  const p=await synced();p.input('甲乙');p.flush();p.enter();assert.equal(p.draft(),'');
  p.input('丙');p.requests[1].ack({ok:true,version:2});await tick();
  assert.equal(p.requests[2].h['X-Sync-Action'],'enter');assert.equal(p.requests[2].body,'');
  p.requests[2].ack({ok:true,version:3});await tick();assert.equal(p.draft(),'丙');
});
test('800 edits send 2400 bytes, not 961200, and 60 empty checks',async()=>{
  const p=await synced('文');
  for(let i=2;i<=800;i++) {
    p.input('文'.repeat(i));p.flush();
    const r=p.requests.at(-1);
    assert.equal(r.body,'文');
    assert.equal(+r.h['X-Sync-Prefix'],i-1);
    assert.equal(+r.h['X-Sync-Version'],i-1);
    r.ack({ok:true,version:i});await tick();
  }
  assert.equal(p.requests.reduce((n,r)=>n+Buffer.byteLength(r.body),0),2400);
  for(let i=0;i<60;i++){
    p.heartbeat();const r=p.requests.at(-1);assert.equal(r.body,'');
    assert.equal(r.h['X-Sync-Action'],'check');r.ack({ok:true,version:800});await tick();
  }
  assert.equal(p.requests.length,860);
});
test('patch boundaries never split a surrogate pair',async()=>{
  const p=await synced('前😀后');p.input('前😂后');p.flush();
  const r=p.requests.at(-1);assert.equal(r.body,'😂');
  assert.equal(r.h['X-Sync-Prefix'],'1');assert.equal(r.h['X-Sync-Suffix'],'1');
});
test('continuous changes have a bounded wait and coalesce',async()=>{
  const p=await synced();for(let i=1;i<=15;i++)p.input('甲'+'乙'.repeat(i));
  p.deadline();assert.equal(p.requests.length,2);assert.equal(p.requests[1].body,'乙'.repeat(15));
});
test('IME candidate and Shift+Enter do not submit',async()=>{
  const p=await synced();p.el('text').fire('compositionstart');p.input('甲乙');p.enter();p.heartbeat();p.flush();
  assert.equal(p.requests.length,1);
  p.el('text').fire('compositionend');p.el('text').fire('keydown',{key:'Enter',shiftKey:true});p.flush();
  assert.equal(p.requests[1].h['X-Sync-Action'],'update');
});
test('empty final patch is a real clear, not an abort',async()=>{
  const p=await synced();p.el('clear').fire('click');p.submit();p.flush();
  const r=p.requests.at(-1);assert.equal(r.h['X-Sync-Action'],'stop');assert.equal(r.body,'');assert.equal(r.h['X-Sync-Prefix'],'0');
});
test('failed click retains both the snapshot and new draft',async()=>{
  const p=phone();await tick();p.input('甲');p.submit();p.input('乙');p.requests[0].fail(new Error());await tick();
  assert.equal(p.draft(),'乙');assert.equal(p.el('backup').value,'甲');assert.ok(p.el('review').open);
  p.el('restore').fire('click');assert.equal(p.draft(),'甲');p.el('previous').fire('click');assert.equal(p.el('backup').value,'乙');
  assert.equal(p.requests.length,1);
});
test('QR expiry keeps both drafts accessible for copying',async()=>{
  const p=phone();await tick();p.input('old');p.submit();p.input('new');p.requests[0].ack({ok:false},401);await tick();
  assert.equal(p.el('expiredDraft').value,'old\n\nnew');assert.equal(p.el('expiredTools').hidden,false);
});
test('network failure during pending Enter never triggers a second commit',async()=>{
  const p=await synced();p.input('甲乙');p.flush();p.enter();p.input('新');
  p.requests[1].fail(new Error());await tick();p.flush();p.heartbeat();
  assert.equal(p.el('backup').value,'甲乙');assert.equal(p.draft(),'新');
  assert.equal(p.requests[2].h['X-Sync-Action'],'abort');assert.equal(p.requests.length,3);
});
test('invalid receipt and stale session cannot resume input',async()=>{
  const p=await synced();p.input('新');p.flush();p.requests[1].ack({ok:true,version:9});await tick();
  assert.equal(p.draft(),'新');assert.equal(p.el('mode-label').textContent,'点击发送');
});
test('hidden page never starts pending unconfirmed input on return',async()=>{
  const p=await synced();p.input('新');p.el('document').hidden=true;p.el('document').fire('visibilitychange');p.flush();
  p.el('document').hidden=false;p.el('document').fire('visibilitychange');await tick();
  assert.equal(p.requests[1].h['X-Sync-Action'],'abort');assert.equal(p.draft(),'新');
});
test('double submit is blocked until the receipt',async()=>{
  const p=phone();await tick();p.input('第一条');p.enter();p.input('第二条');p.enter();p.submit();
  assert.equal(p.requests.length,1);assert.equal(p.requests[0].h['X-Press-Enter'],'1');
  p.requests[0].ack();await tick();p.enter();assert.equal(p.requests[1].body,'第二条');
  assert.notEqual(p.requests[0].h['X-Request-Id'],p.requests[1].h['X-Request-Id']);
});
test('lost receipt requires review before sending again',async()=>{
  const p=phone();await tick();p.input('重要内容');p.submit();p.requests[0].fail(new Error());await tick();
  p.enter();assert.equal(p.requests.length,1);assert.ok(p.el('verify').open);
  p.el('checked').fire('click');assert.equal(p.requests.length,1);
  p.submit();assert.equal(p.requests[1].body,'重要内容');
});
test('a rejected first input does not require extra review',async()=>{
  const p=phone();await tick();p.input('甲');p.submit();p.requests[0].ack({error:'未输入'},412);await tick();
  assert.equal(p.draft(),'甲');p.submit();assert.equal(p.requests.length,2);
});
