/* Register: browser checks before the form posts to the server. */
(function initializeRegistration(){
'use strict';
const form=document.querySelector('#registerForm');
if(!form)return;
const password=document.querySelector('#rpw');
const confirmation=document.querySelector('#rpw2');
function checkPasswords(){confirmation.setCustomValidity(confirmation.value&&confirmation.value!==password.value?'Passwords do not match.':'');window.GatherAuth.clearFormError();}
password.addEventListener('input',checkPasswords);confirmation.addEventListener('input',checkPasswords);
form.addEventListener('submit',function(event){checkPasswords();if(!form.reportValidity())event.preventDefault();});
})();
