// Search, the phone menu and the moving pictures. No server needed.
(function(){
var W=document.body.dataset.w||'',D=window.WIKI||[],q=document.getElementById('q'),hits=document.getElementById('hits'),sel=-1;
function n(s){return s.toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g,'').replace(/&/g,' and ').replace(/[^a-z0-9]+/g,' ').trim()}
var I=D.map(function(r){return {r:r,t:n(r[0]),k:n(r[4]),d:n(r[3]),p:n(r[1])}});
function near(a,b){if(Math.abs(a.length-b.length)>1)return false;for(var i=0;i<a.length&&a[i]===b[i];i++);return a.slice(i+1)===b.slice(i+1)||a.slice(i)===b.slice(i+1)||a.slice(i+1)===b.slice(i)||(a[i]===b[i+1]&&a[i+1]===b[i]&&a.slice(i+2)===b.slice(i+2))}
function word(s,w){if(!s)return 0;if(s===w)return 5;if((' '+s+' ').indexOf(' '+w+' ')>=0)return 4;if((' '+s).indexOf(' '+w)>=0)return 3;return w.length>2&&s.indexOf(w)>=0?1.5:0}
function find(text){var ws=n(text).split(' ').filter(Boolean),all=n(text);if(!ws.length)return[];
 function run(fuzzy){var o=[];I.forEach(function(x){var sum=0;for(var i=0;i<ws.length;i++){var w=ws[i],a=Math.max(word(x.t,w)*10,word(x.k,w)*5,word(x.p,w)*2,word(x.d,w)*2);if(!a&&fuzzy&&w.length>3&&(x.t+' '+x.k).split(' ').some(function(v){return near(v,w)}))a=8;if(!a)return;sum+=a}
 if(x.t===all)sum+=60;else if(x.t.indexOf(all)===0)sum+=15;if(x.r[1]==='Page')sum+=12;o.push([sum/ws.length-x.t.length/50,x.r])});return o.sort(function(a,b){return b[0]-a[0]}).map(function(x){return x[1]})}
 var r=run(false);return r.length?r:run(true)}
function row(r){var a=document.createElement('a');a.href=W+r[2];if(r[5]){var im=document.createElement('img');im.src=W+'img/icons/'+r[5]+'.png';im.alt='';a.appendChild(im)}else a.appendChild(document.createElement('i'));var b=document.createElement('b');b.textContent=r[0];a.appendChild(b);var s=document.createElement('small');s.textContent=(r[1]==='Page'?'':r[1]+(r[3]?': ':''))+r[3];a.appendChild(s);return a}
function show(){sel=-1;hits.textContent='';if(!q.value.trim()){hits.hidden=true;return}var r=find(q.value);r.slice(0,8).forEach(function(x){hits.appendChild(row(x))});
 if(!r.length){var p=document.createElement('p');p.textContent='Nothing found. Try another word.';hits.appendChild(p)}else if(r.length>8){var m=document.createElement('a');m.href=W+'search.html?q='+encodeURIComponent(q.value);m.appendChild(document.createElement('i'));var b=document.createElement('b');b.textContent='All '+r.length+' results';m.appendChild(b);hits.appendChild(m)}hits.hidden=false}
q.addEventListener('input',show);q.addEventListener('focus',show);
q.addEventListener('keydown',function(e){var a=hits.querySelectorAll('a');if(e.key==='Escape'){hits.hidden=true;return}if(e.key==='Enter'&&sel>=0&&a[sel]){e.preventDefault();location.href=a[sel].href;hits.hidden=true;return}if(e.key!=='ArrowDown'&&e.key!=='ArrowUp'||!a.length)return;e.preventDefault();if(sel>=0)a[sel].classList.remove('sel');sel=(sel+(e.key==='ArrowDown'?1:a.length-1)+(sel<0&&e.key==='ArrowUp'?1:0))%a.length;a[sel].classList.add('sel');a[sel].scrollIntoView({block:'nearest'})});
document.addEventListener('click',function(e){if(!e.target.closest('.find'))hits.hidden=true;else if(e.target.closest('#hits a'))hits.hidden=true});
document.addEventListener('keydown',function(e){if(e.key==='/'&&!/INPUT|TEXTAREA/.test(document.activeElement.tagName)){e.preventDefault();q.focus()}});
var R=document.getElementById('results');if(R){var t=new URLSearchParams(location.search).get('q')||'';if(t){q.value=t;var r=find(t);document.getElementById('searchinfo').textContent=r.length?r.length+(r.length===1?' result':' results')+' for "'+t+'"':'Nothing found for "'+t+'". Try another word.';r.slice(0,80).forEach(function(x){R.appendChild(row(x))})}}
var m=document.querySelector('.menu'),pg=document.getElementById('pages');m.addEventListener('click',function(){var o=pg.classList.toggle('open');m.setAttribute('aria-expanded',o);m.textContent=o?'Close the list':'All pages'});
var on=document.querySelector('.tabs .on');if(on)on.parentNode.scrollLeft=on.offsetLeft-20;
var calm=matchMedia('(prefers-reduced-motion:reduce)').matches;document.querySelectorAll('video[data-auto]').forEach(function(v){if(calm||!window.IntersectionObserver){v.controls=true;return}new IntersectionObserver(function(x){if(x[0].isIntersecting){var p=v.play();if(p)p.catch(function(){v.controls=true})}else v.pause()},{threshold:.3}).observe(v)});
})();
