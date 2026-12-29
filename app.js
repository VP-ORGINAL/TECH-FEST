(() => {
  const $=id=>document.getElementById(id);
  const escapeHTML=s=>String(s??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
  const getStored=(storage,key)=>{try{return storage.getItem(key)||''}catch{return ''}};
  const putStored=(storage,key,value)=>{try{value?storage.setItem(key,value):storage.removeItem(key)}catch{}};
  let teamToken=getStored(localStorage,'google-race-team'),adminKey=getStored(sessionStorage,'google-race-admin');
  let state=null,offset=0,adminOK=false,view='race',renderedQuestion='',submitting=false,toastTimer;
  const phases={lobby:'Registration open',running:'Race in progress',finished:'Race finished'};
  const stageDefs=[['Search Sprint',0,5],['Image Detective',5,8],['Treasure Hunt',8,12]];
  const formatTime=seconds=>{const s=Math.max(0,Math.floor(seconds));return String(Math.floor(s/60)).padStart(2,'0')+':'+String(s%60).padStart(2,'0')};
  const toast=message=>{$('toast').textContent=message;$('toast').hidden=false;clearTimeout(toastTimer);toastTimer=setTimeout(()=>$('toast').hidden=true,3200)};
  async function api(path,body,admin=false,token=teamToken){
    const headers={'X-Team-Token':token};
    if(admin)headers['X-Admin-Key']=adminKey;
    const init={headers,cache:'no-store'};
    if(body!==undefined){init.method='POST';headers['Content-Type']='application/json';init.body=JSON.stringify(body)}
    const res=await fetch('/api/'+path,init);
    const data=await res.json();
    if(!res.ok)throw new Error(data.error||'Request failed.');
    return data;
  }
  function connection(ok){$('connection').classList.toggle('off',!ok);$('connection').querySelector('span').textContent=ok?'Live connection':'Disconnected'}
  function accept(s){if(state&&s.serverNow<state.serverNow)return;state=s;offset=s.serverNow-Date.now();if(teamToken&&!s.team){teamToken='';putStored(localStorage,'google-race-team','');renderedQuestion=''}render()}
  async function refresh(){const token=teamToken;try{const result=await api('state',undefined,false,token);connection(true);if(token===teamToken)accept(result)}catch(e){connection(false)}}
  function setView(v){view=['race','board','admin'].includes(v)?v:'race';document.querySelectorAll('[data-view]').forEach(b=>b.classList.toggle('active',b.dataset.view===view));['race','board','admin'].forEach(x=>$(x+'View').hidden=x!==view);if(view==='admin')renderAdmin();window.scrollTo({top:0,behavior:'instant'})}
  document.querySelectorAll('[data-view]').forEach(b=>b.addEventListener('click',()=>{location.hash=b.dataset.view;setView(b.dataset.view)}));
  window.addEventListener('hashchange',()=>setView(location.hash.slice(1)));
  function render(){
    const t=state.team,phase=state.phase;
    $('heroMinutes').textContent=state.minutes;
    $('registrationStatus').textContent=phases[phase].toUpperCase();
    $('joinCount').textContent=state.teamCount+' team'+(state.teamCount===1?'':'s');
    $('landing').hidden=!!t;$('player').hidden=!t;
    $('joinForm').querySelectorAll('input,select,button').forEach(el=>el.disabled=phase!=='lobby');
    if(phase!=='lobby')$('joinMessage').textContent='Registration has closed for this race.';
    else if($('joinMessage').textContent==='Registration has closed for this race.')$('joinMessage').textContent='';
    if(t)renderPlayer(t,phase);
    renderBoard();renderAdmin();tick();
  }
  function renderPlayer(t,phase){
    $('teamTitle').textContent=t.name;
    $('playerStatus').textContent=t.complete?'All challenges solved':phases[phase];
    $('score').textContent=t.score;$('progress').textContent=t.solved+' / '+state.total;$('wrong').textContent=t.wrong;
    const rank=state.board.find(x=>x.name===t.name);$('myRank').textContent=rank?'#'+rank.rank:'—';
    $('stages').innerHTML=stageDefs.map(([name,start,end])=>'<div class="stage '+(t.solved>=end?'done':t.solved>=start?'current':'')+'"><span>'+name+'</span><strong>'+Math.max(0,Math.min(end-start,t.solved-start))+'/'+(end-start)+'</strong></div>').join('');
    let key=phase+':'+t.solved+':'+t.complete;
    if(renderedQuestion===key)return;renderedQuestion=key;
    if(t.complete||phase==='finished'){
      $('challenge').innerHTML='<span class="result-symbol">'+(t.complete?'✓':'■')+'</span><h2>'+(t.complete?'You cracked the final lock!':'Time is up!')+'</h2><p class="muted">You earned <strong>'+t.score+' points</strong> and solved '+t.solved+' of '+state.total+' challenges.</p><button class="primary" id="resultsButton">View leaderboard</button>';
      $('resultsButton').onclick=()=>{location.hash='board';setView('board')};return;
    }
    if(phase==='lobby'){
      $('challenge').innerHTML='<span class="status">READY TO RACE</span><h2 class="waiting">You’re in, '+escapeHTML(t.name)+'!</h2><p class="muted">The race begins when the organizer starts it. Stay on this page. Your first challenge will appear automatically.</p><div class="track"><div style="width:100%"></div></div>';return;
    }
    const q=state.question;if(!q)return;
    $('challenge').innerHTML='<span class="status">'+escapeHTML(q.round)+' · '+(q.index+1)+'/'+state.total+'</span><h2>'+escapeHTML(q.prompt)+'</h2>'+(q.image?'<img class="clue-photo" src="'+escapeHTML(q.image)+'" alt="Mystery landmark to identify">':'')+'<p class="muted">'+escapeHTML(q.hint)+'</p><form id="answerForm" class="answer-actions"><label>Answer<input id="answerInput" name="answer" required maxlength="160" placeholder="Type your answer" autocomplete="off" spellcheck="false"></label><button id="answerSubmit" class="primary">Submit answer</button></form><p class="form-message" id="answerMessage" aria-live="polite"></p><a class="search-link" target="_blank" rel="noopener noreferrer" href="https://www.google.com/">Open Google Search</a>';
    $('answerForm').addEventListener('submit',submitAnswer);
  }
  function tick(){
    if(!state)return;const remaining=state.phase==='lobby'?state.minutes*60:state.phase==='finished'?0:Math.max(0,Math.ceil((state.end-Date.now()-offset)/1000));
    $('clock').textContent=formatTime(remaining);
    $('timeBar').style.width=Math.max(0,Math.min(100,remaining/(state.minutes*60)*100))+'%';
    const button=$('answerSubmit');if(button&&state.team){
      const cooldown=Math.max(0,Math.ceil((state.team.retryAt-Date.now()-offset)/1000));
      button.disabled=submitting||cooldown>0||remaining<=0;button.textContent=cooldown?'Retry in '+cooldown+'s':submitting?'Checking…':'Submit answer';
    }
  }
  function renderBoard(){
    $('boardTeams').textContent=state.teamCount;$('boardDone').textContent=state.board.filter(r=>r.complete).length;
    $('boardPhase').textContent=phases[state.phase];$('emptyBoard').hidden=state.board.length>0;
    const cells=(r,admin=false)=>'<tr><td class="rank">'+r.rank+'</td><td><strong>'+escapeHTML(r.name)+'</strong></td><td>'+escapeHTML(r.college)+'</td><td>'+r.score+'</td><td>'+r.solved+'/'+state.total+'</td>'+(admin?'<td>'+r.wrong+'</td>':'')+'<td>'+(r.solved?formatTime(r.elapsed):'—')+'</td></tr>';
    $('boardRows').innerHTML=state.board.map(r=>cells(r)).join('');
    $('adminRows').innerHTML=state.board.map(r=>cells(r,true)).join('');
  }
  function renderAdmin(){
    $('adminLogin').hidden=adminOK;$('adminDashboard').hidden=!adminOK;if(!adminOK||!state)return;
    $('adminPhase').textContent=phases[state.phase].toUpperCase();
    $('adminSummary').textContent=state.teamCount+' registered team'+(state.teamCount===1?'':'s')+' · '+state.board.filter(r=>r.complete).length+' finished';
    $('duration').disabled=state.phase!=='lobby';$('startButton').disabled=state.phase!=='lobby'||state.teamCount===0;$('endButton').disabled=state.phase!=='running';
  }
  $('joinForm').addEventListener('submit',async e=>{
    e.preventDefault();const button=e.target.querySelector('button');button.disabled=true;$('joinMessage').textContent='';
    try{const data=await api('register',Object.fromEntries(new FormData(e.target)));teamToken=data.token;putStored(localStorage,'google-race-team',teamToken);renderedQuestion='';accept(data.state);toast('Team registered. Save your private team key if you switch devices.')}
    catch(err){$('joinMessage').textContent=err.message}finally{button.disabled=state?.phase!=='lobby'}
  });
  $('reconnectButton').onclick=async()=>{const token=$('reconnectKey').value.trim();if(!token)return toast('Enter your team key.');try{const s=await api('state',undefined,false,token);if(!s.team)throw new Error('Team key not recognized.');teamToken=token;putStored(localStorage,'google-race-team',token);renderedQuestion='';accept(s);toast('Reconnected')}catch(e){toast(e.message)}};
  async function copy(value){if(navigator.clipboard&&window.isSecureContext){await navigator.clipboard.writeText(value);return}const el=document.createElement('textarea');el.value=value;el.style.position='fixed';el.style.opacity='0';document.body.append(el);el.select();const ok=document.execCommand('copy');el.remove();if(!ok)throw new Error('Clipboard not available')}
  $('copyTeamKey').onclick=async()=>{try{await copy(teamToken);toast('Private team key copied. Do not share it with other teams.')}catch{window.prompt('Copy your private team key:',teamToken)}};
  $('leaveTeam').onclick=()=>{if(!confirm('Leave this device? Save your private team key first if you need to reconnect.'))return;teamToken='';putStored(localStorage,'google-race-team','');renderedQuestion='';refresh()};
  async function submitAnswer(e){
    e.preventDefault();if(submitting||!state?.question)return;const input=$('answerInput'),ans=input.value.trim();if(!ans)return;submitting=true;tick();
    try{const data=await api('answer',{index:state.question.index,answer:ans});accept(data.state);if(data.correct){toast('Correct! +10 points')}else{const msg=$('answerMessage');if(msg)msg.textContent='Not quite. Check your search and try again.';input.select()}}
    catch(err){const m=$('answerMessage');if(m)m.textContent=err.message;refresh()}finally{submitting=false;tick()}
  }
  $('adminForm').addEventListener('submit',async e=>{e.preventDefault();adminKey=e.target.key.value.trim();$('adminMessage').textContent='';try{const s=await api('admin/check',{},true);adminOK=true;putStored(sessionStorage,'google-race-admin',adminKey);await refresh();renderAdmin();toast('Organizer dashboard unlocked')}catch(err){adminKey='';$('adminMessage').textContent=err.message}});
  async function adminAction(action,body){$('adminControlMessage').textContent='';try{await api('admin/'+action,body,true);await refresh();toast(action==='start'?'Race started!':action==='end'?'Race finished.':'Event reset.')}catch(e){$('adminControlMessage').textContent=e.message}}
  $('startButton').onclick=()=>{const m=Number($('duration').value);if(!Number.isInteger(m)||m<5||m>60)return $('adminControlMessage').textContent='Choose a duration between 5 and 60 minutes.';if(confirm('Start the race and close registration for everyone?'))adminAction('start',{minutes:m})};
  $('endButton').onclick=()=>{if(confirm('Finish the race for all participants now?'))adminAction('end',{})};
  $('resetButton').onclick=()=>{if(prompt('This deletes all teams and scores. Type RESET to confirm.')==='RESET')adminAction('reset',{confirm:'RESET'})};
  $('adminLogout').onclick=()=>{adminOK=false;adminKey='';putStored(sessionStorage,'google-race-admin','');renderAdmin()};
  $('shareUrl').value=location.origin;
  $('copyLink').onclick=async()=>{try{await copy($('shareUrl').value);toast('Join link copied')}catch{window.prompt('Copy the join link:',$('shareUrl').value)}};
  $('makeQR').onclick=async()=>{
    const link=$('shareUrl').value.trim();try{const u=new URL(link);if(!['http:','https:'].includes(u.protocol))throw Error();}catch{return $('shareMessage').textContent='Enter a valid HTTP or HTTPS join URL.'}
    $('shareMessage').textContent='Loading QR generator…';
    try{if(!window.QRCode){await new Promise((resolve,reject)=>{const script=document.createElement('script');script.src='https://cdn.jsdelivr.net/npm/qrcodejs@1.0.0/qrcode.min.js';script.onload=resolve;script.onerror=reject;document.head.append(script)})}
      const qr=$('qr');qr.innerHTML='';qr.hidden=false;new QRCode(qr,{text:link,width:220,height:220,correctLevel:QRCode.CorrectLevel.M});
      $('shareMessage').textContent='Scan using a phone on the same network.'}
    catch{$('shareMessage').textContent='QR generator could not load. Share the join link instead.'}
  };
  $('exportCsv').onclick=()=>{
    if(!state)return;const quote=v=>{let s=String(v??'');if(/^[=+@-]/.test(s))s="'"+s;return '"'+s.replaceAll('"','""')+'"'};
    const lines=[['Rank','Team','College / Department','Score','Solved','Wrong attempts','Elapsed seconds'],...state.board.map(r=>[r.rank,r.name,r.college,r.score,r.solved,r.wrong,r.elapsed])].map(row=>row.map(quote).join(',')).join('\r\n');
    const url=URL.createObjectURL(new Blob([lines],{type:'text/csv;charset=utf-8'}));const a=document.createElement('a');a.href=url;a.download='Google-Race-Results.csv';a.click();setTimeout(()=>URL.revokeObjectURL(url),1000);
  };
  setView(location.hash.slice(1));refresh();
  if(adminKey){api('admin/check',{},true).then(()=>{adminOK=true;renderAdmin()}).catch(()=>{adminKey='';putStored(sessionStorage,'google-race-admin','')})}
  setInterval(refresh,1800);setInterval(tick,250);
})();
