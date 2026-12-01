/* Register preview validates fields and carries the email to the existing verification flow. */
(function initializeRegistration(){
'use strict';
const form=document.querySelector('#registerForm');
const password=document.querySelector('#rpw');
const confirmation=document.querySelector('#rpw2');
function checkPasswords(){confirmation.setCustomValidity(confirmation.value&&confirmation.value!==password.value?'Passwords do not match.':'');window.GatherAuth.clearFormError();}
password.addEventListener('input',checkPasswords);confirmation.addEventListener('input',checkPasswords);
form.addEventListener('submit',function(event){event.preventDefault();checkPasswords();if(!form.reportValidity())return;const email=document.querySelector('#registerEmail').value.trim();window.GatherAuth.rememberEmailAddress(email);window.GatherMotion.navigate(window.GatherAuth.getPageUrl('verify',email));});
})();
