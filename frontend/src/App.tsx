import { QueryClientProvider } from '@tanstack/react-query'
import { App as AntApp, ConfigProvider } from 'antd'
import viVN from 'antd/locale/vi_VN'
import 'dayjs/locale/vi'
import { RouterProvider } from 'react-router'
import { router } from './routes/router'
import { queryClient } from './services/queryClient'

const theme = {
  token: {
    colorPrimary: '#2563eb',
    colorError: '#b91c1c',
    colorText: '#17263b',
    colorBorder: '#ccd6e3',
    borderRadius: 7,
    controlHeight: 37,
    fontFamily: '"Segoe UI", Arial, sans-serif',
  },
  components: {
    Table: { headerBg: '#f6f8fb', headerSortActiveBg: '#eef2f8', headerSortHoverBg: '#eef2f8', bodySortBg: 'transparent', rowHoverBg: '#f5f8ff' },
    Button: { fontWeight: 600 },
  },
}

export function App() {
  return (
    <ConfigProvider locale={viVN} theme={theme}>
      <AntApp>
        <QueryClientProvider client={queryClient}>
          <RouterProvider router={router} />
        </QueryClientProvider>
      </AntApp>
    </ConfigProvider>
  )
}
