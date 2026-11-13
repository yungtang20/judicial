document.addEventListener('click', event => {
  const command = event.target.dataset.command;
  if (command) window.chrome.webview.postMessage(command);
});
window.chrome.webview.addEventListener('message', event => {
  document.getElementById('result').textContent = event.data;
});
