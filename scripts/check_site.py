"""Verify buildless Pages references, including app previews copied during deploy."""
from html.parser import HTMLParser
from pathlib import Path
import re

root = Path(__file__).resolve().parents[1]
site = root / 'website'
class Links(HTMLParser):
    def __init__(self):
        super().__init__()
        self.links, self.ids = [], set()
    def handle_starttag(self, tag, attrs):
        values = dict(attrs)
        if 'id' in values:
            assert values['id'] not in self.ids, 'Duplicate ID'
            self.ids.add(values['id'])
        self.links += [values[k] for k in ('href', 'src') if k in values]

page = Links()
page.feed((site / 'index.html').read_text(encoding='utf-8'))
for link in page.links:
    if link.startswith(('https:', 'data:')):
        continue
    if link.startswith('#'):
        assert link == '#' or link[1:] in page.ids, f'Missing anchor: {link}'
        continue
    path = site / link
    if link.startswith('assets/widgets-'):
        path = root / 'docs/images' / Path(link).name
    assert path.is_file(), f'Missing file: {link}'
for name in ('light', 'dark', 'industrial'):
    assert (root / f'docs/images/widgets-{name}.png').is_file()
css = (site / 'style.css').read_text(encoding='utf-8')
assert 'prefers-reduced-motion' in css and 'focus-visible' in css
assert not re.search(r'<(?:script|link)[^>]+(?:src|href)="https?://', (site/'index.html').read_text(encoding='utf-8'))
print(f'Site checks passed: {len(page.links)} links; self-hosted assets; three current previews.')

# All three product pages share the same family navigation and integration guide.
family_html = (Path(__file__).resolve().parents[1]/'website/index.html').read_text(encoding='utf-8')
assert 'aria-label="Chronos 系列项目"' in family_html
for product in ('Monitoring', 'Widgets', 'Agents'):
    assert f'https://jimmy-xuzimo.github.io/Chronos-{product}/' in family_html
    assert f'https://github.com/Jimmy-xuzimo/Chronos-{product}' in family_html
for asset in ('suite.css', 'suite.js'):
    assert (Path(__file__).resolve().parents[1]/'website'/asset).is_file()
assert (Path(__file__).resolve().parents[1]/'docs/CHRONOS_ECOSYSTEM.md').is_file()
print('Chronos family navigation, repository links and integration guide verified.')
