const root = document.documentElement;
const toggle = document.querySelector('#theme-toggle');
const preview = document.querySelector('#hero-preview');
let palette = 'macaron';
function syncTheme() {
  const dark = root.dataset.theme === 'dark';
  toggle.setAttribute('aria-label', `切换到${dark ? '浅色' : '深色'}模式`);
  toggle.setAttribute('aria-pressed', String(dark));
  preview.src = `assets/widgets-${palette === 'industrial' ? 'industrial' : dark ? 'dark' : 'light'}.png`;
  document.querySelector('#preview-open').href = preview.src;
  preview.alt = `当前版本 WPF 组件${palette === 'industrial' ? '工业废土深色' : dark ? '深色' : '浅色'}渲染预览，全部使用虚构演示数据`;
  document.querySelector('meta[name="theme-color"]').content = dark ? '#111623' : '#f4f5f9';
}
toggle.addEventListener('click', () => {
  root.dataset.theme = root.dataset.theme === 'dark' ? 'light' : 'dark';
  try { localStorage.setItem('chronos-site-theme', root.dataset.theme); } catch {}
  syncTheme();
});
const names = {macaron:'彩色',mint:'薄荷绿',sky:'天空蓝',lavender:'薰衣紫',industrial:'工业废土'};
document.querySelectorAll('.swatch[data-palette]').forEach(button => button.addEventListener('click', () => {
  palette = button.dataset.palette;
  root.dataset.palette = palette;
  document.querySelectorAll('.swatch[data-palette]').forEach(item => {
    item.classList.toggle('selected', item === button);
    item.setAttribute('aria-pressed', String(item === button));
  });
  document.querySelector('#palette-name').textContent = names[palette];
  syncTheme();
}));
document.querySelector('#opacity-demo').addEventListener('input', event => {
  const value = Number(event.target.value);
  document.querySelector('#opacity-value').textContent = `${value}%`;
  document.querySelector('.glass-sample').style.setProperty('--sample-alpha', 1 - value / 100);
});
document.querySelector('#arrange-demo').addEventListener('click', event => {
  const arranged = document.querySelector('.mini-desktop').classList.toggle('arranged');
  event.currentTarget.firstChild.textContent = arranged ? '还原自由排布 ' : '演示一键排布 ';
  event.currentTarget.setAttribute('aria-pressed', String(arranged));
  document.querySelector('#arrange-status').textContent = arranged ? '已在右侧整理为紧凑单页网格，实际列数随屏幕调整。' : '已恢复自由排布示意。';
});
if ('IntersectionObserver' in window && !matchMedia('(prefers-reduced-motion: reduce)').matches) {
  const observer = new IntersectionObserver(entries => entries.forEach(entry => {
    if (entry.isIntersecting) { entry.target.classList.add('visible'); observer.unobserve(entry.target); }
  }), {threshold: .08});
  document.querySelectorAll('.reveal').forEach(element => { element.classList.add('will-reveal'); observer.observe(element); });
}
syncTheme();

