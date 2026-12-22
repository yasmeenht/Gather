// Keep keyboard focus inside the shared dialog.
document.addEventListener('keydown', e => {
 if(e.key!=='Tab')return;
 const modal=document.querySelector('#modalHost [role="dialog"]')||document.querySelector('#hub [role="dialog"]');
 if(!modal)return;const items=[...modal.querySelectorAll('button,input,select,textarea,a[href]')].filter(x=>!x.disabled&&x.getClientRects().length);
 if(!items.length)return;const first=items[0],last=items[items.length-1];
 if(e.shiftKey&&(document.activeElement===first||!modal.contains(document.activeElement))){e.preventDefault();last.focus()}
 else if(!e.shiftKey&&(document.activeElement===last||!modal.contains(document.activeElement))){e.preventDefault();first.focus()}
});
